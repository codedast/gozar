using ServiceLib.Gozar;

namespace ServiceLib.Tests.Gozar;

public class GozarRoutingTests
{
    [Test]
    public async Task Rules_AreValidJson_WithExpectedFinalRule()
    {
        foreach (var json in new[] { GozarRouting.IranDirectRules, GozarRouting.GlobalRules })
        {
            var rules = JsonSerializer.Deserialize<List<RulesItem>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
            await rules.Last().OutboundTag.Should().BeEqualTo("proxy");
            await rules.Any(r => r.Ip?.Contains("geoip:private") == true).Should().BeTrue();
        }
    }

    [Test]
    public async Task IranDirect_SendsIranianTrafficDirect_GlobalDoesNot()
    {
        await GozarRouting.IranDirectRules.Contains("geoip:ir").Should().BeTrue();
        await GozarRouting.IranDirectRules.Contains("geosite:category-ir").Should().BeTrue();
        await GozarRouting.GlobalRules.Contains("geoip:ir").Should().BeFalse();
    }
}
