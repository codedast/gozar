using System.Security.Cryptography;
using System.Buffers.Binary;
using ServiceLib.Gozar;

namespace ServiceLib.Tests.Gozar;

public class TgWsProxyTests
{
    /// <summary>
    /// Regression: the counter must carry past 255 (checked arithmetic used to throw after 4 KB,
    /// killing every Telegram connection). Compared with an independent big-integer CTR.
    /// </summary>
    [Test]
    public async Task AesCtr_LongStream_MatchesReference()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var iv = Enumerable.Repeat((byte)0xff, 14).Concat(new byte[] { 0xff, 0xf0 }).ToArray();
        var data = RandomNumberGenerator.GetBytes(300_000);

        var actual = (byte[])data.Clone();
        var ctr = new AesCtr(key, iv);
        ctr.Transform(actual.AsSpan(0, 1000));
        ctr.Transform(actual.AsSpan(1000));

        using var aes = System.Security.Cryptography.Aes.Create();
        aes.Key = key;
        var expected = (byte[])data.Clone();
        var counter = new System.Numerics.BigInteger(iv, isUnsigned: true, isBigEndian: true);
        var mod = System.Numerics.BigInteger.One << 128;
        for (var off = 0; off < expected.Length; off += 16)
        {
            var block = new byte[16];
            var cb = counter.ToByteArray(isUnsigned: true, isBigEndian: true);
            cb.CopyTo(block, 16 - cb.Length);
            var ks = aes.EncryptEcb(block, System.Security.Cryptography.PaddingMode.None);
            for (var i = 0; i < 16 && off + i < expected.Length; i++)
            {
                expected[off + i] ^= ks[i];
            }
            counter = (counter + 1) % mod;
        }
        await Assert.That(actual.SequenceEqual(expected)).IsTrue();
    }

    /// <summary>Builds a client init the way Telegram does for a "dd" secret proxy.</summary>
    private static (byte[] init, AesCtr enc, AesCtr dec) ClientInit(byte[] secret, short dcIdx)
    {
        var init = new byte[64];
        RandomNumberGenerator.Fill(init);
        init[0] = 0x11;
        new byte[] { 0xdd, 0xdd, 0xdd, 0xdd }.CopyTo(init, 56);
        BinaryPrimitives.WriteInt16LittleEndian(init.AsSpan(60), dcIdx);
        var enc = new AesCtr(SHA256.HashData([.. init.AsSpan(8, 32), .. secret]), init.AsSpan(40, 16).ToArray());
        var encrypted = (byte[])init.Clone();
        enc.Transform(encrypted);
        var sent = (byte[])init.Clone();
        encrypted.AsSpan(56, 8).CopyTo(sent.AsSpan(56));
        var rev = init.AsSpan(8, 48).ToArray().Reverse().ToArray();
        var dec = new AesCtr(SHA256.HashData([.. rev.AsSpan(0, 32), .. secret]), rev.AsSpan(32, 16).ToArray());
        return (sent, enc, dec);
    }

    [Test]
    public async Task Handshake_DecodesDcMediaAndTag_RejectsWrongSecret()
    {
        var secret = RandomNumberGenerator.GetBytes(16);
        var (init, _, _) = ClientInit(secret, -4);
        var hs = TgWsProxy.TryHandshake(init, secret);
        await (hs is not null).Should().BeTrue();
        await hs!.Dc.Should().BeEqualTo(4);
        await hs.IsMedia.Should().BeTrue();
        await (TgWsProxy.TryHandshake(init, RandomNumberGenerator.GetBytes(16)) is null).Should().BeTrue();
    }

    [Test]
    public async Task RelayInit_CarriesTagAndDc_WhenDecrypted()
    {
        var init = TgWsProxy.GenerateRelayInit([0xef, 0xef, 0xef, 0xef], 2);
        var dec = new AesCtr(init.AsSpan(8, 32).ToArray(), init.AsSpan(40, 16).ToArray());
        var plain = (byte[])init.Clone();
        dec.Transform(plain);
        await plain.AsSpan(56, 4).ToArray().Should().BeEquivalentTo(new byte[] { 0xef, 0xef, 0xef, 0xef });
        await BinaryPrimitives.ReadInt16LittleEndian(plain.AsSpan(60)).Should().BeEqualTo((short)2);
        await (init[0] != 0xef).Should().BeTrue();
    }

    [Test]
    public async Task Link_IsDdSecretOnLoopback()
    {
        var link = TgWsProxy.TelegramLink(21443, new byte[16]);
        await link.Should().BeEqualTo("tg://proxy?server=127.0.0.1&port=21443&secret=dd00000000000000000000000000000000");
    }

    private static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    /// <summary>
    /// Local stand-in for the owner's Cloudflare Worker: accepts ws://…/apiws?dst=IP and relays to IP:443
    /// through a SOCKS5 proxy (GOZAR_SOCKS, e.g. 127.0.0.1:10808), because Telegram is blocked here.
    /// </summary>
    private static async Task RunFakeWorker(HttpListener http, string socksHost, int socksPort, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var ctx = await http.GetContextAsync();
            _ = Task.Run(async () =>
            {
                var wsCtx = await ctx.AcceptWebSocketAsync(null);
                var ws = wsCtx.WebSocket;
                var dst = ctx.Request.QueryString["dst"]!;
                using var tcp = new TcpClient();
                await tcp.ConnectAsync(socksHost, socksPort);
                var s = tcp.GetStream();
                await s.WriteAsync(new byte[] { 5, 1, 0 });
                await s.ReadExactlyAsync(new byte[2]);
                var ip = IPAddress.Parse(dst).GetAddressBytes();
                await s.WriteAsync(new byte[] { 5, 1, 0, 1, ip[0], ip[1], ip[2], ip[3], 1, 187 });
                await s.ReadExactlyAsync(new byte[10]);
                var up = Task.Run(async () =>
                {
                    var buf = new byte[65536];
                    while (true)
                    {
                        var r = await ws.ReceiveAsync(buf, ct);
                        if (r.MessageType == System.Net.WebSockets.WebSocketMessageType.Close) return;
                        await s.WriteAsync(buf.AsMemory(0, r.Count), ct);
                    }
                });
                var down = Task.Run(async () =>
                {
                    var buf = new byte[65536];
                    int n;
                    while ((n = await s.ReadAsync(buf, ct)) > 0)
                    {
                        await ws.SendAsync(buf.AsMemory(0, n), System.Net.WebSockets.WebSocketMessageType.Binary, true, ct);
                    }
                });
                await Task.WhenAny(up, down);
            });
        }
    }

    /// <summary>Real network test: req_pq_multi to Telegram DC2 through the proxy. Set GOZAR_NET_TESTS=1.</summary>
    [Test]
    public async Task EndToEnd_ReqPqMulti_GetsResPQ()
    {
        if (Environment.GetEnvironmentVariable("GOZAR_NET_TESTS") != "1")
        {
            return;
        }
        var secret = RandomNumberGenerator.GetBytes(16);
        var port = FreePort();
        var workers = new List<string>();
        if (Environment.GetEnvironmentVariable("GOZAR_WORKER") is { } realWorker)
        {
            workers.Add(realWorker);
        }
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        HttpListener? http = null;
        if (Environment.GetEnvironmentVariable("GOZAR_SOCKS") is { } socks)
        {
            var wport = FreePort();
            http = new HttpListener();
            http.Prefixes.Add($"http://127.0.0.1:{wport}/");
            http.Start();
            var parts = socks.Split(':');
            _ = RunFakeWorker(http, parts[0], int.Parse(parts[1]), cts.Token);
            workers.Add($"ws://127.0.0.1:{wport}");
        }
        using var proxy = new TgWsProxy(secret, port, workers);
        proxy.Timing = m => Console.WriteLine("TIMING " + m);
        proxy.Start();
        for (var round = 0; round < 3; round++)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            await OneReqPq(port, secret, cts.Token);
            Console.WriteLine($"TIMING round {round}: resPQ after {sw.ElapsedMilliseconds} ms");
        }
        http?.Stop();
    }

    private static async Task OneReqPq(int port, byte[] secret, CancellationToken ct)
    {
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, port);
        var s = tcp.GetStream();
        var (init, enc, dec) = ClientInit(secret, 2);
        await s.WriteAsync(init);

        // unencrypted MTProto message: auth_key_id=0, msg_id, length, req_pq_multi#be7e8ef1 nonce
        var body = new byte[20];
        BinaryPrimitives.WriteUInt32LittleEndian(body, 0xbe7e8ef1);
        RandomNumberGenerator.Fill(body.AsSpan(4));
        var msg = new byte[20 + body.Length];
        BinaryPrimitives.WriteInt64LittleEndian(msg.AsSpan(8), DateTimeOffset.UtcNow.ToUnixTimeSeconds() << 32);
        BinaryPrimitives.WriteInt32LittleEndian(msg.AsSpan(16), body.Length);
        body.CopyTo(msg, 20);
        var packet = new byte[4 + msg.Length];
        BinaryPrimitives.WriteInt32LittleEndian(packet, msg.Length);
        msg.CopyTo(packet, 4);
        enc.Transform(packet);
        await s.WriteAsync(packet);

        var head = new byte[4];
        await s.ReadExactlyAsync(head, cts.Token);
        dec.Transform(head);
        var len = BinaryPrimitives.ReadInt32LittleEndian(head);
        var resp = new byte[len];
        await s.ReadExactlyAsync(resp, cts.Token);
        dec.Transform(resp);
        await BinaryPrimitives.ReadUInt32LittleEndian(resp.AsSpan(20)).Should().BeEqualTo(0x05162463u); // resPQ
    }
}
