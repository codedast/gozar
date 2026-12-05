using ServiceLib.Gozar;

namespace ServiceLib.Tests.Gozar;

public class LocalPortRulesTests
{
    [Test]
    public async Task IsAllowed_RangeOnly()
    {
        await LocalPortRules.IsAllowed(1023).Should().BeFalse();
        await LocalPortRules.IsAllowed(1024).Should().BeTrue();
        await LocalPortRules.IsAllowed(20808).Should().BeTrue();
        await LocalPortRules.IsAllowed(65536).Should().BeFalse();
    }

    [Test]
    public async Task IsFree_DetectsListeningPort()
    {
        using var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        await LocalPortRules.IsFree(port).Should().BeFalse();
        l.Stop();
        await LocalPortRules.IsFree(port).Should().BeTrue();
    }
}
