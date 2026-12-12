using System.Net;
using ServiceLib.Gozar;

namespace ServiceLib.Tests.Gozar;

public class CleanIpFinderTests
{
    private static bool InCidr(string ip, string cidr)
    {
        var parts = cidr.Split('/');
        var a = IPAddress.Parse(ip).GetAddressBytes();
        var n = IPAddress.Parse(parts[0]).GetAddressBytes();
        var bits = int.Parse(parts[1]);
        var ai = ((uint)a[0] << 24) | ((uint)a[1] << 16) | ((uint)a[2] << 8) | a[3];
        var ni = ((uint)n[0] << 24) | ((uint)n[1] << 16) | ((uint)n[2] << 8) | n[3];
        var mask = bits == 0 ? 0u : uint.MaxValue << (32 - bits);
        return (ai & mask) == (ni & mask);
    }

    [Test]
    public async Task SamplesDistinctAddressesInsideTheRanges()
    {
        var ips = CleanIpFinder.Sample(CleanIpFinder.CloudflareIpv4, 200, new Random(1));
        await Assert.That(ips.Count).IsEqualTo(200);
        await Assert.That(ips.Distinct().Count()).IsEqualTo(200);
        await Assert.That(ips.All(ip => CleanIpFinder.CloudflareIpv4.Any(c => InCidr(ip, c)))).IsTrue();
    }

    [Test]
    public async Task SkipsNetworkAndBroadcastAddresses()
    {
        var ips = CleanIpFinder.Sample(["10.1.2.0/30"], 10, new Random(2));
        // A /30 has two host addresses: .1 and .2.
        await Assert.That(ips.OrderBy(x => x).ToList()).IsEquivalentTo(new List<string> { "10.1.2.1", "10.1.2.2" });
    }

    [Test]
    public async Task HighOctetRangesDoNotOverflow()
    {
        var ips = CleanIpFinder.Sample(["190.93.240.0/20", "198.41.128.0/17"], 50, new Random(3));
        await Assert.That(ips.Count).IsEqualTo(50);
    }

    [Test]
    public async Task IgnoresInvalidRanges()
    {
        await Assert.That(CleanIpFinder.Sample(["nonsense", "2606:4700::/32", "1.2.3.4/40"], 5, new Random(4))).IsEmpty();
    }

    [Test]
    public async Task RanksTlsFirstThenLatencyAndDropsUnreachable()
    {
        var ranked = CleanIpFinder.Rank(
        [
            new("a", true, false, 20),
            new("b", true, true, 90),
            new("c", false, false, -1),
            new("d", true, true, 40),
        ]);
        await Assert.That(ranked.Select(r => r.Ip).ToList()).IsEquivalentTo(new List<string> { "d", "b", "a" });
        await Assert.That(ranked[0].Ip).IsEqualTo("d");
        await Assert.That(ranked[2].Ip).IsEqualTo("a");
    }

    [Test]
    public async Task SniFallsBackToHostThenAddress()
    {
        var withHost = new ProfileItem { Sni = "s.example.com", Address = "a.example.com" };
        withHost.SetTransportExtra(new TransportExtraItem { Host = "h.example.com" });
        await Assert.That(CleanIpFinder.SniOf(withHost)).IsEqualTo("s.example.com");
        var hostOnly = new ProfileItem { Address = "a.example.com" };
        hostOnly.SetTransportExtra(new TransportExtraItem { Host = "h.example.com,x.example.com" });
        await Assert.That(CleanIpFinder.SniOf(hostOnly)).IsEqualTo("h.example.com");
        await Assert.That(CleanIpFinder.SniOf(new ProfileItem { Address = "a.example.com" })).IsEqualTo("a.example.com");
    }

    [Test]
    public async Task OnlyTlsServersWithADomainQualify()
    {
        await Assert.That(CleanIpFinder.IsCandidateServer(new ProfileItem { StreamSecurity = "tls", Address = "a.example.com" })).IsTrue();
        await Assert.That(CleanIpFinder.IsCandidateServer(new ProfileItem { StreamSecurity = "tls", Address = "1.2.3.4", Sni = "a.example.com" })).IsTrue();
        await Assert.That(CleanIpFinder.IsCandidateServer(new ProfileItem { StreamSecurity = "tls", Address = "1.2.3.4" })).IsFalse();
        await Assert.That(CleanIpFinder.IsCandidateServer(new ProfileItem { StreamSecurity = "reality", Address = "a.example.com" })).IsFalse();
    }

    [Test]
    public async Task CloneKeepsTheDomainForTlsAndHost()
    {
        var src = new ProfileItem { IndexId = "x", IsSub = true, Address = "srv.example.com", Port = 443, StreamSecurity = "tls", Network = "ws", Remarks = "A" };
        var c = CleanIpFinder.CloneWithIp(src, "104.16.1.2", "A ip");
        await Assert.That(c.Address).IsEqualTo("104.16.1.2");
        await Assert.That(c.Sni).IsEqualTo("srv.example.com");
        await Assert.That(c.GetTransportExtra().Host).IsEqualTo("srv.example.com");
        await Assert.That(c.IsSub).IsFalse();
        await Assert.That(c.IndexId).IsEqualTo("");
        await Assert.That(src.Address).IsEqualTo("srv.example.com");
    }

    [Test]
    public async Task CloneKeepsAnExplicitSniAndHost()
    {
        var src = new ProfileItem { Address = "1.1.1.9", Sni = "sni.example.com", StreamSecurity = "tls", Network = "xhttp" };
        src.SetTransportExtra(new TransportExtraItem { Host = "host.example.com" });
        var c = CleanIpFinder.CloneWithIp(src, "104.16.1.3", "r");
        await Assert.That(c.Sni).IsEqualTo("sni.example.com");
        await Assert.That(c.GetTransportExtra().Host).IsEqualTo("host.example.com");
    }

    [Test]
    public async Task BuiltInFofaKeyUnmasksToAWellFormedKey()
    {
        await Assert.That(CleanIpFinder.FofaKeyLooksValid).IsTrue();
    }

    [Test]
    public async Task ParsesFofaResultsKeepingDistinctIpv4()
    {
        var json = """{"error":false,"results":[["104.16.1.1","443"],["104.16.1.1","443"],["2606:4700::1","443"],["172.64.2.2","443"],["bad","443"]]}""";
        await Assert.That(CleanIpFinder.ParseFofa(json)).IsEquivalentTo(new List<string> { "104.16.1.1", "172.64.2.2" });
    }

    [Test]
    public async Task FofaErrorsGiveNothing()
    {
        await Assert.That(CleanIpFinder.ParseFofa("""{"error":true,"errmsg":"401"}""")).IsEmpty();
        await Assert.That(CleanIpFinder.ParseFofa("not json")).IsEmpty();
        await Assert.That(CleanIpFinder.ParseFofa(null)).IsEmpty();
    }

    [Test]
    public async Task FofaQueryUsesTheCountry()
    {
        await Assert.That(CleanIpFinder.FofaQuery(" ir ")).Contains("country=\"IR\"");
    }

    [Test]
    [Arguments("0123456789abcdef0123456789ABCDEF", "0123456789abcdef0123456789abcdef")]
    [Arguments("  0123456789abcdef0123456789abcdef  ", "0123456789abcdef0123456789abcdef")]
    public async Task AcceptsAWellFormedUserKey(string input, string expected)
    {
        await Assert.That(CleanIpFinder.NormalizeFofaKey(input)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("")]
    [Arguments("short")]
    [Arguments("0123456789abcdef0123456789abcdeg")]
    [Arguments(null)]
    public async Task RejectsMalformedUserKeys(string? input)
    {
        await Assert.That(CleanIpFinder.NormalizeFofaKey(input)).IsNull();
    }
}
