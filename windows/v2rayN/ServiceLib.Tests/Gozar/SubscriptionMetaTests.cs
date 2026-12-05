using ServiceLib.Gozar;

namespace ServiceLib.Tests.Gozar;

public class SubscriptionMetaTests
{
    [Test]
    public async Task FromHeaders_ParsesFullInfo()
    {
        var headers = new Dictionary<string, string>
        {
            ["Subscription-Userinfo"] = "upload=100; download=200; total=1073741824; expire=1790000000",
            ["profile-title"] = "base64:" + Convert.ToBase64String(Encoding.UTF8.GetBytes("لینک تست")),
            ["profile-update-interval"] = "12",
        };
        var m = SubscriptionMeta.FromHeaders(headers, 5);
        await m.UsedBytes.Should().BeEqualTo(300L);
        await m.TotalBytes.Should().BeEqualTo(1073741824L);
        await m.ExpireEpochSec.Should().BeEqualTo(1790000000L);
        await m.Title.Should().BeEqualTo("لینک تست");
        await m.UpdateIntervalHours.Should().BeEqualTo(12);
    }

    [Test]
    public async Task MissingHeaders_StayUnknown()
    {
        var m = SubscriptionMeta.FromHeaders(new Dictionary<string, string>(), 1);
        await m.UsedBytes.Should().BeNull();
        await m.TotalBytes.Should().BeNull();
        await m.ExpireEpochSec.Should().BeNull();
        await m.Title.Should().BeNull();
        await m.UpdateIntervalHours.Should().BeNull();
    }

    [Test]
    public async Task ZeroExpireIsUnknown_ZeroTotalKept()
    {
        var m = SubscriptionMeta.FromHeaders(new Dictionary<string, string> { ["subscription-userinfo"] = "upload=0;download=0;total=0;expire=0" }, 1);
        await m.TotalBytes.Should().BeEqualTo(0L);
        await m.ExpireEpochSec.Should().BeNull();
    }

    [Test]
    public async Task ToleratesGarbage_AndClampsInterval()
    {
        var info = SubscriptionMeta.ParseUserInfo(" Upload = 1.5e3 ;download=abc; total=-5; bogus ; expire=10");
        await info["upload"].Should().BeEqualTo(1500L);
        await info.ContainsKey("download").Should().BeFalse();
        await info.ContainsKey("total").Should().BeFalse();
        var hi = SubscriptionMeta.FromHeaders(new Dictionary<string, string> { ["profile-update-interval"] = "100000" }, 0);
        await hi.UpdateIntervalHours.Should().BeEqualTo(SubscriptionMeta.MaxIntervalHours);
        await SubscriptionMeta.ParseTitle("base64:@@@").Should().BeNull();
    }
}
