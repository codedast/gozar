namespace ServiceLib.Gozar;

/// <summary>
/// Owner decision (same rules as the Android app): remind before a subscription runs out — 3 days
/// left, 90% of the data used — and when it has run out; once per event (a renewal changes the
/// event key, so the next reminder can fire again).
/// </summary>
public static class AccountAlerts
{
    public enum Kind { ExpiresSoon, Expired, QuotaLow, QuotaUsed }

    public sealed record Alert(Kind Kind, string Key, long DaysLeft = 0, int PercentUsed = 0);

    public const long SoonDays = 3;
    public const double QuotaWarnFraction = 0.9;
    private const long DayMs = 24L * 60 * 60 * 1000;

    /// <summary>The most important alert not yet sent for this subscription, or null. Pure; unit-tested.</summary>
    public static Alert? Due(SubscriptionMeta? meta, long nowMs, IReadOnlyCollection<string> sent)
    {
        if (meta is null)
        {
            return null;
        }
        var candidates = new List<Alert>();
        if (meta.ExpireEpochSec is { } exp)
        {
            var left = exp * 1000 - nowMs;
            if (left <= 0)
            {
                candidates.Add(new Alert(Kind.Expired, $"expired:{exp}"));
            }
            else if (left <= SoonDays * DayMs)
            {
                candidates.Add(new Alert(Kind.ExpiresSoon, $"soon:{exp}", DaysLeft: (left + DayMs - 1) / DayMs));
            }
        }
        var used = (meta.UploadBytes ?? 0) + (meta.DownloadBytes ?? 0);
        var hasUsage = meta.UploadBytes is not null || meta.DownloadBytes is not null;
        if (hasUsage && meta.TotalBytes is { } total && total > 0)
        {
            var fraction = (double)used / total;
            if (fraction >= 1.0)
            {
                candidates.Add(new Alert(Kind.QuotaUsed, $"used:{total}"));
            }
            else if (fraction >= QuotaWarnFraction)
            {
                candidates.Add(new Alert(Kind.QuotaLow, $"low:{total}", PercentUsed: (int)(fraction * 100)));
            }
        }
        return candidates.FirstOrDefault(a => !sent.Contains(a.Key));
    }
}
