using ServiceLib.Gozar;

namespace ServiceLib.Tests.Gozar;

public class AccountAlertsTests
{
    private const long Now = 1_800_000_000_000L;
    private const long Day = 24L * 60 * 60 * 1000;

    private static SubscriptionMeta Expiring(long inMs) => new() { ExpireEpochSec = (Now + inMs) / 1000 };

    [Test]
    public async Task NoAlertWithoutFiguresOrWhenFar()
    {
        await Assert.That(AccountAlerts.Due(null, Now, [])).IsNull();
        await Assert.That(AccountAlerts.Due(new SubscriptionMeta(), Now, [])).IsNull();
        await Assert.That(AccountAlerts.Due(Expiring(10 * Day), Now, [])).IsNull();
        await Assert.That(AccountAlerts.Due(new SubscriptionMeta { UploadBytes = 0, DownloadBytes = 50, TotalBytes = 100 }, Now, [])).IsNull();
    }

    [Test]
    public async Task ExpiringSoon_RoundsDaysUp()
    {
        var a = AccountAlerts.Due(Expiring(2 * Day + 1000), Now, [])!;
        await Assert.That(a.Kind).IsEqualTo(AccountAlerts.Kind.ExpiresSoon);
        await Assert.That(a.DaysLeft).IsEqualTo(3L);
    }

    [Test]
    public async Task ExpiredAndQuota()
    {
        await Assert.That(AccountAlerts.Due(Expiring(-1000), Now, [])!.Kind).IsEqualTo(AccountAlerts.Kind.Expired);
        var low = AccountAlerts.Due(new SubscriptionMeta { UploadBytes = 0, DownloadBytes = 92, TotalBytes = 100 }, Now, [])!;
        await Assert.That(low.Kind).IsEqualTo(AccountAlerts.Kind.QuotaLow);
        await Assert.That(low.PercentUsed).IsEqualTo(92);
        await Assert.That(AccountAlerts.Due(new SubscriptionMeta { UploadBytes = 60, DownloadBytes = 50, TotalBytes = 100 }, Now, [])!.Kind)
            .IsEqualTo(AccountAlerts.Kind.QuotaUsed);
    }

    [Test]
    public async Task OncePerEvent_RenewalFiresAgain()
    {
        var first = AccountAlerts.Due(Expiring(Day), Now, [])!;
        await Assert.That(AccountAlerts.Due(Expiring(Day), Now, [first.Key])).IsNull();
        await Assert.That(AccountAlerts.Due(Expiring(Day + 1000), Now, [first.Key])!.Kind).IsEqualTo(AccountAlerts.Kind.ExpiresSoon);
    }
}
