using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;

namespace ServiceLib.Gozar;

/// <summary>
/// "Clean IP" finder for servers behind Cloudflare (ported from the earlier gozartahrim Alt IP Finder):
/// samples addresses from Cloudflare's public IPv4 ranges and keeps the ones this network reaches,
/// checked with a TCP connect plus a TLS handshake that uses the server's own SNI. A working address
/// can replace the server's address (SNI / Host stay the original domain), which helps when an ISP
/// blocks or slows the Cloudflare addresses the domain normally resolves to.
/// Tests always leave through the physical network adapter, never through gozar's own tunnel:
/// the point is what the user's ISP lets through.
/// </summary>
public static class CleanIpFinder
{
    /// <summary>Cloudflare's published IPv4 ranges (https://www.cloudflare.com/ips-v4). Built in, because
    /// cloudflare.com itself is often unreachable from the networks this is meant for.</summary>
    public static readonly string[] CloudflareIpv4 =
    [
        "173.245.48.0/20", "103.21.244.0/22", "103.22.200.0/22", "103.31.4.0/22", "141.101.64.0/18",
        "108.162.192.0/18", "190.93.240.0/20", "188.114.96.0/20", "197.234.240.0/22", "198.41.128.0/17",
        "162.158.0.0/15", "104.16.0.0/13", "104.24.0.0/14", "172.64.0.0/13", "131.0.72.0/22",
    ];

    public sealed record Result(string Ip, bool TcpOk, bool TlsOk, int LatencyMs);

    // ---------- FOFA (optional source) ----------
    // The owner's FOFA API key is kept only in masked form (never as plain text in the source, never
    // logged, never shown, never saved to settings). A shipped program can always be taken apart, so
    // this keeps the key out of casual reach (source, strings dumps), it is not a secret store.
    private static readonly byte[] FofaMask = [0x43, 0x66, 0xDA, 0x89, 0xDC, 0x99, 0xBF, 0x39, 0x77, 0x6F, 0xEF, 0x3B, 0xEC, 0xD6, 0x78, 0xF0, 0xBF, 0xFB, 0x64, 0x2D, 0x3B, 0x35, 0x16, 0x9F, 0x00, 0x48, 0x6B, 0xD0, 0x7B, 0xE4, 0xAE, 0xD4];
    private static readonly byte[] FofaData = [0x26, 0x56, 0xED, 0xBC, 0xE8, 0xAE, 0x86, 0x01, 0x43, 0x5A, 0xDD, 0x0D, 0x8E, 0xB5, 0x19, 0xC8, 0xD9, 0xCD, 0x53, 0x1C, 0x0D, 0x00, 0x21, 0xA7, 0x65, 0x7E, 0x53, 0xB5, 0x4E, 0x82, 0x9B, 0xB0];
    private const string FofaSearchUrl = "https://fofa.info/api/v1/search/all";

    private static string FofaKey()
    {
        var k = new char[FofaData.Length];
        for (var i = 0; i < k.Length; i++)
        {
            k[i] = (char)(FofaData[i] ^ FofaMask[i]);
        }
        return new string(k);
    }

    /// <summary>A user-entered FOFA key (32 hex characters), or null when empty / not a key.</summary>
    public static string? NormalizeFofaKey(string? input)
    {
        var k = input?.Trim().ToLowerInvariant();
        return k is { Length: 32 } && k.All(Uri.IsHexDigit) ? k : null;
    }

    /// <summary>True when the built-in key unmasks to a well-formed key (checked by tests, never printed).</summary>
    public static bool FofaKeyLooksValid => FofaKey() is { Length: 32 } k && k.All(Uri.IsHexDigit);

    /// <summary>FOFA query for Cloudflare-served hosts in a country (ISO code, e.g. IR).</summary>
    public static string FofaQuery(string country) =>
        $"\"cloudflare\" && country=\"{country.Trim().ToUpperInvariant()}\" && port=\"443\" && server==\"cloudflare\"";

    /// <summary>
    /// IPv4 addresses FOFA has seen answering as Cloudflare in <paramref name="country"/>. Goes out the
    /// normal way (through the tunnel when connected: fofa.info is often blocked). Empty on any error;
    /// the request URL (it contains the key) is never logged.
    /// </summary>
    public static async Task<List<string>> FetchFofaAsync(string country, int size, CancellationToken ct, string? userKey = null)
    {
        try
        {
            var q = Convert.ToBase64String(Encoding.UTF8.GetBytes(FofaQuery(country)));
            var key = NormalizeFofaKey(userKey) ?? FofaKey();
            var url = $"{FofaSearchUrl}?key={key}&qbase64={Uri.EscapeDataString(q)}&fields=ip,port&size={size}";
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            var text = await client.GetStringAsync(url, ct);
            return ParseFofa(text);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            Logging.SaveLog($"CleanIp FOFA request failed: {ex.GetType().Name}");
            return [];
        }
    }

    /// <summary>Distinct IPv4 addresses from a FOFA search response (results: [[ip, port], ...]).</summary>
    public static List<string> ParseFofa(string? json)
    {
        try
        {
            var node = JsonNode.Parse(json ?? "");
            if (node?["error"]?.GetValue<bool>() == true)
            {
                return [];
            }
            return [.. (node?["results"]?.AsArray() ?? [])
                .Select(r => r is JsonArray a && a.Count > 0 ? a[0]?.ToString() : r?.ToString())
                .Where(ip => IPAddress.TryParse(ip, out var a) && a.AddressFamily == AddressFamily.InterNetwork)
                .Select(ip => ip!)
                .Distinct()];
        }
        catch (Exception)
        {
            return [];
        }
    }

    /// <summary>True when the server can use another Cloudflare address: TLS with a domain name to keep as SNI.</summary>
    public static bool IsCandidateServer(ProfileItem p) =>
        p.StreamSecurity == Global.StreamSecurity && SniOf(p) is { Length: > 0 } sni && !IPAddress.TryParse(sni, out _);

    /// <summary>The name TLS must keep presenting: explicit SNI, else the Host header, else the original address.</summary>
    public static string SniOf(ProfileItem p) =>
        p.Sni.IsNotEmpty() ? p.Sni : p.GetTransportExtra().Host is { Length: > 0 } host ? host.Split(',')[0].Trim() : p.Address;

    /// <summary>
    /// Copy of <paramref name="source"/> that connects to <paramref name="ip"/> while TLS and the HTTP Host
    /// keep the original domain (otherwise Cloudflare cannot route it). Not a subscription item
    /// (IsSub = false), so refreshing the subscription keeps it.
    /// </summary>
    public static ProfileItem CloneWithIp(ProfileItem source, string ip, string remarks)
    {
        var name = SniOf(source);
        var clone = JsonUtils.DeepCopy(source)!;
        clone.IndexId = string.Empty;
        clone.IsSub = false;
        clone.Address = ip;
        clone.Remarks = remarks;
        if (clone.Sni.IsNullOrEmpty())
        {
            clone.Sni = name;
        }
        var transport = clone.GetTransportExtra();
        if (transport.Host.IsNullOrEmpty() && clone.Network is "ws" or "xhttp" or "httpupgrade" or "h2")
        {
            clone.SetTransportExtra(transport with { Host = name });
        }
        return clone;
    }

    /// <summary>Distinct random host addresses from the ranges (network and broadcast addresses skipped).</summary>
    public static List<string> Sample(IReadOnlyList<string> cidrs, int count, Random rng)
    {
        var result = new HashSet<string>();
        var parsed = cidrs.Select(ParseCidr).Where(c => c is not null).Select(c => c!.Value).ToList();
        if (parsed.Count == 0 || count <= 0)
        {
            return [];
        }
        // Weighted by size, so the big ranges are not under-sampled.
        var total = parsed.Sum(c => (double)c.Size);
        for (var attempts = 0; result.Count < count && attempts < count * 20; attempts++)
        {
            var pick = rng.NextDouble() * total;
            var (start, size) = parsed[^1];
            foreach (var c in parsed)
            {
                if (pick < c.Size)
                {
                    (start, size) = c;
                    break;
                }
                pick -= c.Size;
            }
            var offset = size <= 2 ? 0u : (uint)rng.NextInt64(1, size - 1);
            result.Add(ToIp(start + offset));
        }
        return [.. result];
    }

    /// <summary>Tests the candidates (at most <paramref name="concurrency"/> at a time) and returns
    /// them best first: TLS OK, then lowest latency.</summary>
    public static async Task<List<Result>> TestAsync(IEnumerable<string> ips, int port, string sni, int concurrency,
        TimeSpan timeout, Action<Result>? onResult, CancellationToken ct)
    {
        var bind = PhysicalIpv4();
        var results = new List<Result>();
        using var gate = new SemaphoreSlim(Math.Max(1, concurrency));
        var tasks = ips.Select(async ip =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var r = await TestOneAsync(ip, port, sni, bind, timeout, ct);
                lock (results)
                {
                    results.Add(r);
                }
                onResult?.Invoke(r);
            }
            finally
            {
                gate.Release();
            }
        }).ToList();
        try
        {
            await Task.WhenAll(tasks);
        }
        catch (OperationCanceledException)
        {
            // keep what finished
        }
        lock (results)
        {
            return Rank(results);
        }
    }

    public static List<Result> Rank(IEnumerable<Result> results) =>
        [.. results.Where(r => r.TcpOk).OrderByDescending(r => r.TlsOk).ThenBy(r => r.LatencyMs)];

    private static async Task<Result> TestOneAsync(string ip, int port, string sni, IPAddress? bind, TimeSpan timeout, CancellationToken ct)
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        if (bind is not null)
        {
            // Strong host model: a socket bound to the physical adapter's address leaves through
            // that adapter, not through gozar's TUN (the kill switch allows gozar.exe).
            socket.Bind(new IPEndPoint(bind, 0));
        }
        var sw = Stopwatch.StartNew();
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeout);
            await socket.ConnectAsync(IPAddress.Parse(ip), port, cts.Token);
            var tcpMs = (int)sw.ElapsedMilliseconds;
            try
            {
                await using var stream = new NetworkStream(socket, ownsSocket: false);
                await using var tls = new SslStream(stream, false, (_, _, _, _) => true);
                await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
                {
                    TargetHost = sni,
                    EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                }, cts.Token);
                return new Result(ip, true, true, (int)sw.ElapsedMilliseconds);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                return new Result(ip, true, false, tcpMs);
            }
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return new Result(ip, false, false, -1);
        }
    }

    /// <summary>IPv4 address of the adapter that holds the real default route (not gozar's TUN, not loopback).</summary>
    public static IPAddress? PhysicalIpv4()
    {
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up
                    || ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel
                    || ni.Name.Contains("singbox", StringComparison.OrdinalIgnoreCase)
                    || ni.Name.Contains("xray_tun", StringComparison.OrdinalIgnoreCase)
                    || ni.Description.Contains("wintun", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                var props = ni.GetIPProperties();
                if (!props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
                {
                    continue;
                }
                var addr = props.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address;
                if (addr is not null)
                {
                    return addr;
                }
            }
        }
        catch (NetworkInformationException)
        {
        }
        return null;
    }

    private static (uint Start, uint Size)? ParseCidr(string cidr)
    {
        var parts = cidr.Split('/');
        if (parts.Length != 2 || !IPAddress.TryParse(parts[0], out var a) || a.AddressFamily != AddressFamily.InterNetwork
            || !int.TryParse(parts[1], out var prefix) || prefix is < 8 or > 32)
        {
            return null;
        }
        var b = a.GetAddressBytes();
        var start = ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
        var size = prefix == 32 ? 1u : 1u << (32 - prefix);
        return (start & ~(size - 1), size);
    }

    private static string ToIp(uint v) => $"{v >> 24}.{(v >> 16) & 0xFF}.{(v >> 8) & 0xFF}.{v & 0xFF}";
}
