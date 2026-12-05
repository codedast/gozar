using ServiceLib.Gozar;

namespace ServiceLib.Tests.Gozar;

public class FastConnectTests
{
    [Test]
    public async Task Race_SkipsUnreachableAddress()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        // 192.0.2.1 (TEST-NET-1) is never routable, so it stalls like a filtered IP.
        var sw = Stopwatch.StartNew();
        using var socket = await FastConnect.RaceAsync([IPAddress.Parse("192.0.2.1"), IPAddress.Loopback], port, CancellationToken.None);
        await socket.Connected.Should().BeTrue();
        await (sw.Elapsed < FastConnect.PerAddressTimeout).Should().BeTrue();
    }

    [Test]
    public async Task Race_FailsWhenNothingConnects()
    {
        var threw = false;
        try
        {
            using var s = await FastConnect.RaceAsync([IPAddress.Loopback], 1, CancellationToken.None);
        }
        catch (Exception ex) when (ex is SocketException or TimeoutException)
        {
            threw = true;
        }
        await threw.Should().BeTrue();
    }
}
