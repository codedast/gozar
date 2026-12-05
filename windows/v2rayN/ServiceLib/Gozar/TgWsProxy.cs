using System.Buffers.Binary;
using System.Net.Http;
using System.Net.Security;
using System.Net.WebSockets;

namespace ServiceLib.Gozar;

/// <summary>
/// Telegram-only helper route (owner decision, based on the MIT-licensed Flowseal/tg-ws-proxy).
/// A local MTProto proxy on 127.0.0.1 that Telegram connects to; each connection is re-encrypted
/// and carried over Telegram's own WebSocket endpoint (kws*.web.telegram.org/apiws), with a
/// direct TCP fallback to the DC. It only understands Telegram's obfuscated MTProto, so browsers
/// and other apps cannot use it as a general proxy. Unlike upstream, the third-party Cloudflare
/// relay list is not used: traffic goes only to Telegram's own servers.
/// </summary>
public sealed class TgWsProxy : IDisposable
{
    public const int DefaultPort = 21443;

    private const int HandshakeLen = 64, SkipLen = 8, PrekeyLen = 32, IvLen = 16, ProtoTagPos = 56, DcIdxPos = 60;
    private static readonly byte[] TagAbridged = [0xef, 0xef, 0xef, 0xef];
    private static readonly byte[] TagIntermediate = [0xee, 0xee, 0xee, 0xee];
    private static readonly byte[] TagSecure = [0xdd, 0xdd, 0xdd, 0xdd];

    /// <summary>Telegram DC IPs (same table as upstream); DC2/DC4 WebSocket goes to 149.154.167.220.</summary>
    public static readonly IReadOnlyDictionary<int, string> DcIps = new Dictionary<int, string>
    {
        [1] = "149.154.175.50", [2] = "149.154.167.51", [3] = "149.154.175.100",
        [4] = "149.154.167.91", [5] = "149.154.171.5", [203] = "91.105.192.100",
    };

    public static readonly IReadOnlyDictionary<int, string> WsRedirects = new Dictionary<int, string>
    {
        [2] = "149.154.167.220", [4] = "149.154.167.220",
    };

    private readonly byte[] _secret;
    private readonly int _port;
    private readonly IReadOnlyList<string> _workers;
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private int _active;

    /// <param name="workers">Owner's own Cloudflare Worker domains (relay/gozar-telegram-worker.js), tried when Telegram's WebSocket is blocked.</param>
    public TgWsProxy(byte[] secret, int port, IReadOnlyList<string>? workers = null)
    {
        _workers = workers ?? [];
        if (secret.Length != 16)
        {
            throw new ArgumentException("secret must be 16 bytes", nameof(secret));
        }
        _secret = secret;
        _port = port;
    }

    public bool Running => _listener is not null;
    public int ActiveConnections => _active;
    public DateTimeOffset LastActivity { get; private set; } = DateTimeOffset.UtcNow;

    /// <summary>Link that adds this proxy to Telegram (Desktop or mobile) with one click.</summary>
    public static string TelegramLink(int port, byte[] secret) =>
        $"tg://proxy?server=127.0.0.1&port={port}&secret=dd{Convert.ToHexStringLower(secret)}";

    public void Start()
    {
        if (_listener is not null)
        {
            return;
        }
        _cts = new CancellationTokenSource();
        // Loopback only: never reachable from other devices on the network.
        _listener = new TcpListener(IPAddress.Loopback, _port);
        _listener.Start();
        _ = AcceptLoopAsync(_listener, _cts.Token);
    }

    public void Stop()
    {
        _cts?.Cancel();
        _listener?.Stop();
        _listener = null;
    }

    public void Dispose() => Stop();

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(ct);
            }
            catch (Exception) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (SocketException)
            {
                continue;
            }
            _ = HandleClientAsync(client, ct);
        }
    }

    /// <summary>Diagnostics hook: per-connection route timing (no addresses or secrets).</summary>
    public Action<string>? Timing { get; set; }

    private static readonly TimeSpan DirectRetryAfter = TimeSpan.FromMinutes(10);
    private DateTimeOffset _directBlockedUntil = DateTimeOffset.MinValue;

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        Interlocked.Increment(ref _active);
        LastActivity = DateTimeOffset.UtcNow;
        try
        {
            using (client)
            {
                client.NoDelay = true;
                var stream = client.GetStream();
                var init = new byte[HandshakeLen];
                using (var hsTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    hsTimeout.CancelAfter(TimeSpan.FromSeconds(10));
                    await stream.ReadExactlyAsync(init, hsTimeout.Token);
                }
                if (TryHandshake(init, _secret) is not { } hs)
                {
                    return; // wrong secret / not MTProto: drop silently
                }
                var relayInit = GenerateRelayInit(hs.ProtoTag, hs.IsMedia ? -hs.Dc : hs.Dc);
                var crypto = CryptoContext.Create(hs.PrekeyIv, _secret, relayInit);
                var proto = BinaryPrimitives.ReadUInt32LittleEndian(hs.ProtoTag);

                // Telegram's own WebSocket is blocked on many networks (e.g. Iran). After one failure,
                // go straight to the Worker for a while instead of waiting ~16 s on every connection.
                var sw = System.Diagnostics.Stopwatch.StartNew();
                DcIps.TryGetValue(hs.Dc, out var ip);
                var (ws, direct) = await RaceRoutesAsync(hs, ip, ct);
                Timing?.Invoke($"dc{hs.Dc} {(ws is null ? "no websocket route" : direct ? "direct websocket" : "worker")} after {sw.ElapsedMilliseconds} ms");
                if (ws is not null)
                {
                    using (ws)
                    {
                        await ws.SendAsync(relayInit, WebSocketMessageType.Binary, true, ct);
                        await BridgeWebSocketAsync(stream, ws, crypto, direct ? new MsgSplitter(relayInit, proto) : null, ct);
                    }
                    return;
                }
                if (ip is null)
                {
                    return;
                }
                await BridgeTcpAsync(stream, ip, relayInit, crypto, ct);
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or WebSocketException or OperationCanceledException or EndOfStreamException)
        {
            // Connection-level failures only affect that Telegram connection.
        }
        finally
        {
            Interlocked.Decrement(ref _active);
            LastActivity = DateTimeOffset.UtcNow;
        }
    }

    // ---------- protocol ----------

    public sealed record Handshake(int Dc, bool IsMedia, byte[] ProtoTag, byte[] PrekeyIv);

    /// <summary>Decodes the client's 64-byte obfuscated2 init using the proxy secret.</summary>
    public static Handshake? TryHandshake(byte[] init, byte[] secret)
    {
        var prekeyIv = init.AsSpan(SkipLen, PrekeyLen + IvLen).ToArray();
        var key = SHA256.HashData([.. prekeyIv.AsSpan(0, PrekeyLen), .. secret]);
        var dec = new AesCtr(key, prekeyIv.AsSpan(PrekeyLen).ToArray());
        var plain = (byte[])init.Clone();
        dec.Transform(plain);
        var tag = plain.AsSpan(ProtoTagPos, 4).ToArray();
        if (!tag.AsSpan().SequenceEqual(TagAbridged) && !tag.AsSpan().SequenceEqual(TagIntermediate) && !tag.AsSpan().SequenceEqual(TagSecure))
        {
            return null;
        }
        var dcIdx = BinaryPrimitives.ReadInt16LittleEndian(plain.AsSpan(DcIdxPos, 2));
        var dc = Math.Abs((int)dcIdx);
        if (dc >= 10000)
        {
            dc -= 10000; // test DCs map to production IPs here
        }
        return new Handshake(dc, dcIdx < 0, tag, prekeyIv);
    }

    /// <summary>Standard obfuscated2 init towards Telegram (no secret), carrying proto tag and DC.</summary>
    public static byte[] GenerateRelayInit(byte[] protoTag, int dcIdx)
    {
        var rnd = new byte[HandshakeLen];
        while (true)
        {
            RandomNumberGenerator.Fill(rnd);
            if (rnd[0] == 0xef)
            {
                continue;
            }
            var first = BinaryPrimitives.ReadUInt32LittleEndian(rnd);
            if (first is 0x44414548 or 0x54534f50 or 0x20544547 or 0xeeeeeeee or 0xdddddddd or 0x02010316)
            {
                continue;
            }
            if (BinaryPrimitives.ReadUInt32LittleEndian(rnd.AsSpan(4)) == 0)
            {
                continue;
            }
            break;
        }
        var enc = new AesCtr(rnd.AsSpan(SkipLen, PrekeyLen).ToArray(), rnd.AsSpan(SkipLen + PrekeyLen, IvLen).ToArray());
        var encrypted = (byte[])rnd.Clone();
        enc.Transform(encrypted);
        Span<byte> tail = stackalloc byte[8];
        protoTag.CopyTo(tail);
        BinaryPrimitives.WriteInt16LittleEndian(tail[4..], (short)dcIdx);
        RandomNumberGenerator.Fill(tail[6..]);
        var result = (byte[])rnd.Clone();
        for (var i = 0; i < 8; i++)
        {
            // keystream = encrypted ^ plain; the tail is sent encrypted
            result[ProtoTagPos + i] = (byte)(tail[i] ^ encrypted[ProtoTagPos + i] ^ rnd[ProtoTagPos + i]);
        }
        return result;
    }

    public sealed class CryptoContext
    {
        public required AesCtr ClientDec { get; init; }
        public required AesCtr ClientEnc { get; init; }
        public required AesCtr TgEnc { get; init; }
        public required AesCtr TgDec { get; init; }

        public static CryptoContext Create(byte[] clientPrekeyIv, byte[] secret, byte[] relayInit)
        {
            var cDecKey = SHA256.HashData([.. clientPrekeyIv.AsSpan(0, PrekeyLen), .. secret]);
            var cDec = new AesCtr(cDecKey, clientPrekeyIv.AsSpan(PrekeyLen).ToArray());
            var rev = clientPrekeyIv.Reverse().ToArray();
            var cEncKey = SHA256.HashData([.. rev.AsSpan(0, PrekeyLen), .. secret]);
            var cEnc = new AesCtr(cEncKey, rev.AsSpan(PrekeyLen).ToArray());
            cDec.Skip(HandshakeLen);

            var tEnc = new AesCtr(relayInit.AsSpan(SkipLen, PrekeyLen).ToArray(), relayInit.AsSpan(SkipLen + PrekeyLen, IvLen).ToArray());
            var relayRev = relayInit.AsSpan(SkipLen, PrekeyLen + IvLen).ToArray().Reverse().ToArray();
            var tDec = new AesCtr(relayRev.AsSpan(0, PrekeyLen).ToArray(), relayRev.AsSpan(PrekeyLen).ToArray());
            tEnc.Skip(HandshakeLen);
            return new CryptoContext { ClientDec = cDec, ClientEnc = cEnc, TgEnc = tEnc, TgDec = tDec };
        }
    }

    /// <summary>Splits the outgoing stream into whole MTProto transport packets, one per WS frame.</summary>
    public sealed class MsgSplitter
    {
        private readonly AesCtr _dec;
        private readonly uint _proto;
        private readonly List<byte> _cipher = [];
        private readonly List<byte> _plain = [];
        private bool _disabled;

        public MsgSplitter(byte[] relayInit, uint proto)
        {
            _dec = new AesCtr(relayInit.AsSpan(8, 32).ToArray(), relayInit.AsSpan(40, 16).ToArray());
            _dec.Skip(HandshakeLen);
            _proto = proto;
        }

        public List<byte[]> Split(byte[] chunk)
        {
            if (_disabled)
            {
                return [chunk];
            }
            _cipher.AddRange(chunk);
            var plain = (byte[])chunk.Clone();
            _dec.Transform(plain);
            _plain.AddRange(plain);
            var parts = new List<byte[]>();
            var offset = 0;
            while (offset < _cipher.Count)
            {
                var len = NextLen(offset, _cipher.Count - offset);
                if (len is null)
                {
                    break;
                }
                if (len <= 0)
                {
                    parts.Add(_cipher.GetRange(offset, _cipher.Count - offset).ToArray());
                    offset = _cipher.Count;
                    _disabled = true;
                    break;
                }
                parts.Add(_cipher.GetRange(offset, len.Value).ToArray());
                offset += len.Value;
            }
            _cipher.RemoveRange(0, offset);
            _plain.RemoveRange(0, offset);
            return parts;
        }

        public byte[]? Flush() => _cipher.Count == 0 ? null : _cipher.ToArray();

        private int? NextLen(int offset, int avail)
        {
            if (_proto == 0xefefefef)
            {
                var first = _plain[offset];
                int payload, header;
                if (first is 0x7f or 0xff)
                {
                    if (avail < 4)
                    {
                        return null;
                    }
                    payload = (_plain[offset + 1] | _plain[offset + 2] << 8 | _plain[offset + 3] << 16) * 4;
                    header = 4;
                }
                else
                {
                    payload = (first & 0x7f) * 4;
                    header = 1;
                }
                if (payload <= 0)
                {
                    return 0;
                }
                return avail < header + payload ? null : header + payload;
            }
            if (avail < 4)
            {
                return null;
            }
            var len = (_plain[offset] | _plain[offset + 1] << 8 | _plain[offset + 2] << 16 | _plain[offset + 3] << 24) & 0x7fffffff;
            if (len <= 0)
            {
                return 0;
            }
            return avail < 4 + len ? null : 4 + len;
        }
    }

    // ---------- transport ----------

    private static IEnumerable<string> WsDomains(int dc, bool media)
    {
        if (dc == 203)
        {
            dc = 2;
        }
        return media
            ? [$"kws{dc}-1.web.telegram.org", $"kws{dc}.web.telegram.org"]
            : [$"kws{dc}.web.telegram.org", $"kws{dc}-1.web.telegram.org"];
    }

    private static async Task<ClientWebSocket?> ConnectWebSocketAsync(int dc, bool media, CancellationToken ct)
    {
        WsRedirects.TryGetValue(dc, out var pinnedIp);
        foreach (var domain in WsDomains(dc, media))
        {
            var ws = new ClientWebSocket();
            ws.Options.AddSubProtocol("binary");
            var handler = new SocketsHttpHandler
            {
                ConnectTimeout = TimeSpan.FromSeconds(6),
                UseProxy = false, // direct to Telegram; never via the system proxy
                ConnectCallback = async (ctx, token) =>
                {
                    if (pinnedIp is null)
                    {
                        return await FastConnect.ConnectAsync(ctx, token);
                    }
                    var socket = await FastConnect.RaceAsync([IPAddress.Parse(pinnedIp)], ctx.DnsEndPoint.Port, token);
                    return new NetworkStream(socket, ownsSocket: true);
                },
            };
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(8));
                await ws.ConnectAsync(new Uri($"wss://{domain}/apiws"), new HttpMessageInvoker(handler), timeout.Token);
                return ws;
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or HttpRequestException or SocketException or TimeoutException)
            {
                ws.Dispose();
            }
        }
        return null;
    }

    /// <summary>
    /// Direct Telegram WebSocket is free but blocked on many networks (e.g. Iran); the Worker works
    /// there but uses the owner's quota. Start direct first; if it has not opened within
    /// <see cref="WorkerHeadStart"/>, start the Worker too and take whichever opens first. After a
    /// direct failure, skip direct for <see cref="DirectRetryAfter"/>.
    /// </summary>
    private async Task<(ClientWebSocket? Ws, bool Direct)> RaceRoutesAsync(Handshake hs, string? ip, CancellationToken ct)
    {
        using var losers = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var tryDirect = DateTimeOffset.UtcNow >= _directBlockedUntil;
        var directTask = tryDirect ? ConnectWebSocketAsync(hs.Dc, hs.IsMedia, losers.Token) : Task.FromResult<ClientWebSocket?>(null);
        Task<ClientWebSocket?>? workerTask = null;
        if (ip is not null && _workers.Count > 0)
        {
            if (tryDirect)
            {
                await Task.WhenAny(directTask, Task.Delay(WorkerHeadStart, ct));
            }
            if (!directTask.IsCompleted || directTask.Result is null)
            {
                workerTask = ConnectWorkerAsync(_workers, ip, hs.Dc, losers.Token);
            }
        }

        var pending = new List<Task<ClientWebSocket?>> { directTask };
        if (workerTask is not null)
        {
            pending.Add(workerTask);
        }
        while (pending.Count > 0)
        {
            var done = await Task.WhenAny(pending);
            pending.Remove(done);
            var ws = await done;
            if (done == directTask && ws is null && tryDirect)
            {
                _directBlockedUntil = DateTimeOffset.UtcNow + DirectRetryAfter;
            }
            if (ws is not null)
            {
                if (done != directTask && tryDirect)
                {
                    _directBlockedUntil = DateTimeOffset.UtcNow + DirectRetryAfter; // direct lost the race
                }
                losers.Cancel();
                foreach (var other in pending)
                {
                    _ = other.ContinueWith(t => { if (t.IsCompletedSuccessfully) t.Result?.Dispose(); }, TaskScheduler.Default);
                }
                return (ws, done == directTask);
            }
        }
        return (null, false);
    }

    private static readonly TimeSpan WorkerHeadStart = TimeSpan.FromSeconds(1);

    /// <summary>The owner's worker relays only to Telegram IPs (enforced in the worker itself).</summary>
    private static async Task<ClientWebSocket?> ConnectWorkerAsync(IReadOnlyList<string> workers, string dcIp, int dc, CancellationToken ct)
    {
        foreach (var domain in workers)
        {
            var ws = new ClientWebSocket();
            var handler = new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(8), UseProxy = false, ConnectCallback = FastConnect.ConnectAsync };
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(10));
                // A full "ws://host:port" entry is accepted for local tests only; real workers are wss.
                var baseUri = domain.StartsWith("ws://", StringComparison.OrdinalIgnoreCase) ? domain : $"wss://{domain}";
                await ws.ConnectAsync(new Uri($"{baseUri}/apiws?dst={dcIp}&dc={dc}"), new HttpMessageInvoker(handler), timeout.Token);
                return ws;
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or HttpRequestException or SocketException or TimeoutException)
            {
                ws.Dispose();
            }
        }
        return null;
    }

    private static async Task BridgeWebSocketAsync(NetworkStream client, ClientWebSocket ws, CryptoContext c, MsgSplitter? splitter, CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var up = Task.Run(async () =>
        {
            var buf = new byte[65536];
            while (true)
            {
                var n = await client.ReadAsync(buf, linked.Token);
                if (n == 0)
                {
                    if (splitter?.Flush() is { } tail)
                    {
                        await ws.SendAsync(tail, WebSocketMessageType.Binary, true, linked.Token);
                    }
                    return;
                }
                var chunk = buf.AsSpan(0, n).ToArray();
                c.ClientDec.Transform(chunk);
                c.TgEnc.Transform(chunk);
                foreach (var part in splitter?.Split(chunk) ?? [chunk])
                {
                    await ws.SendAsync(part, WebSocketMessageType.Binary, true, linked.Token);
                }
            }
        }, linked.Token);
        var down = Task.Run(async () =>
        {
            var buf = new byte[65536];
            while (true)
            {
                var r = await ws.ReceiveAsync(buf, linked.Token);
                if (r.MessageType == WebSocketMessageType.Close)
                {
                    return;
                }
                var chunk = buf.AsSpan(0, r.Count).ToArray();
                c.TgDec.Transform(chunk);
                c.ClientEnc.Transform(chunk);
                await client.WriteAsync(chunk, linked.Token);
            }
        }, linked.Token);
        await Task.WhenAny(up, down);
        linked.Cancel();
    }

    private static async Task BridgeTcpAsync(NetworkStream client, string ip, byte[] relayInit, CryptoContext c, CancellationToken ct)
    {
        using var remote = await FastConnect.RaceAsync([IPAddress.Parse(ip)], 443, ct);
        using var rs = new NetworkStream(remote, ownsSocket: false);
        await rs.WriteAsync(relayInit, ct);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        async Task Pump(Stream from, Stream to, AesCtr a, AesCtr b)
        {
            var buf = new byte[65536];
            int n;
            while ((n = await from.ReadAsync(buf, linked.Token)) > 0)
            {
                var chunk = buf.AsSpan(0, n).ToArray();
                a.Transform(chunk);
                b.Transform(chunk);
                await to.WriteAsync(chunk, linked.Token);
            }
        }
        await Task.WhenAny(Pump(client, rs, c.ClientDec, c.TgEnc), Pump(rs, client, c.TgDec, c.ClientEnc));
        linked.Cancel();
    }
}

/// <summary>AES-256-CTR with a 128-bit big-endian counter (as used by MTProto obfuscation).</summary>
public sealed class AesCtr
{
    private readonly Aes _aes;
    private readonly byte[] _counter;
    private readonly byte[] _block = new byte[16];
    private int _used = 16;

    public AesCtr(byte[] key, byte[] iv)
    {
        _aes = Aes.Create();
        _aes.Key = key;
        _counter = (byte[])iv.Clone();
    }

    public void Transform(Span<byte> data)
    {
        for (var i = 0; i < data.Length; i++)
        {
            if (_used == 16)
            {
                _aes.EncryptEcb(_counter, _block, PaddingMode.None);
                // The counter byte must wrap 255 → 0 (carry). The solution builds with
                // CheckForOverflowUnderflow, so this has to be explicitly unchecked.
                for (var j = 15; j >= 0 && unchecked(++_counter[j]) == 0; j--)
                {
                }
                _used = 0;
            }
            data[i] ^= _block[_used++];
        }
    }

    public void Skip(int count) => Transform(new byte[count]);
}
