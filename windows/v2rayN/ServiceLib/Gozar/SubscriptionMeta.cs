using System.Globalization;

namespace ServiceLib.Gozar;

/// <summary>
/// Service-declared subscription info from response headers
/// (subscription-userinfo, profile-title, profile-update-interval).
/// Null means the server did not declare the value; nothing is inferred.
/// Mirrors the Android SubscriptionMeta (docs/DECISIONS.md).
/// </summary>
public sealed record SubscriptionMeta
{
    public const int MinIntervalHours = 1;
    public const int MaxIntervalHours = 24 * 7;
    private const int MaxTitleLength = 64;

    public long? UploadBytes { get; init; }
    public long? DownloadBytes { get; init; }
    public long? TotalBytes { get; init; }

    /// <summary>Unix seconds; null when absent or 0.</summary>
    public long? ExpireEpochSec { get; init; }

    public string? Title { get; init; }
    public int? UpdateIntervalHours { get; init; }

    /// <summary>Local time (Unix ms) of the successful fetch these values came from.</summary>
    public long FetchedAtMs { get; init; }

    [JsonIgnore]
    public long? UsedBytes => UploadBytes is null && DownloadBytes is null ? null : (UploadBytes ?? 0) + (DownloadBytes ?? 0);

    public static SubscriptionMeta FromHeaders(IReadOnlyDictionary<string, string> headers, long fetchedAtMs)
    {
        string? H(string name) => headers.FirstOrDefault(kv => string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase)).Value;

        var info = ParseUserInfo(H("subscription-userinfo"));
        int? interval = null;
        if (double.TryParse(H("profile-update-interval")?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var h)
            && double.IsFinite(h) && h > 0)
        {
            interval = (int)Math.Clamp(h, MinIntervalHours, MaxIntervalHours);
        }
        return new SubscriptionMeta
        {
            UploadBytes = info.GetValueOrDefault("upload"),
            DownloadBytes = info.GetValueOrDefault("download"),
            TotalBytes = info.GetValueOrDefault("total"),
            ExpireEpochSec = info.GetValueOrDefault("expire") is > 0 and var e ? e : null,
            Title = ParseTitle(H("profile-title")),
            UpdateIntervalHours = interval,
            FetchedAtMs = fetchedAtMs,
        };
    }

    /// <summary>"upload=1; download=2; total=3; expire=4", tolerant of spacing, case and decimals.</summary>
    public static Dictionary<string, long?> ParseUserInfo(string? value)
    {
        var result = new Dictionary<string, long?>();
        if (string.IsNullOrWhiteSpace(value))
        {
            return result;
        }
        foreach (var part in value.Split([';', ',']))
        {
            var kv = part.Split('=', 2);
            if (kv.Length != 2)
            {
                continue;
            }
            if (double.TryParse(kv[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) && n >= 0)
            {
                result[kv[0].Trim().ToLowerInvariant()] = (long)n;
            }
        }
        return result;
    }

    /// <summary>Plain text or "base64:&lt;data&gt;"; control characters stripped, length capped.</summary>
    public static string? ParseTitle(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        var raw = value.Trim();
        string? decoded = raw;
        if (raw.StartsWith("base64:", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                decoded = Encoding.UTF8.GetString(Convert.FromBase64String(raw[7..]));
            }
            catch (FormatException)
            {
                decoded = null;
            }
        }
        if (decoded is null)
        {
            return null;
        }
        var clean = new string(decoded.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (clean.Length > MaxTitleLength)
        {
            clean = clean[..MaxTitleLength];
        }
        return clean.Length == 0 ? null : clean;
    }
}

/// <summary>Persists <see cref="SubscriptionMeta"/> per subscription id, only after a successful fetch and parse.</summary>
public static class SubscriptionMetaStore
{
    private static readonly Lock _lock = new();
    private static string FilePath => Utils.GetConfigPath("gozar_submeta.json");

    public static SubscriptionMeta? Get(string subId)
    {
        lock (_lock)
        {
            return Load().GetValueOrDefault(subId);
        }
    }

    public static void Save(string subId, SubscriptionMeta meta)
    {
        lock (_lock)
        {
            var all = Load();
            all[subId] = meta;
            File.WriteAllText(FilePath, JsonSerializer.Serialize(all));
        }
    }

    public static void Remove(string subId)
    {
        lock (_lock)
        {
            var all = Load();
            if (all.Remove(subId))
            {
                File.WriteAllText(FilePath, JsonSerializer.Serialize(all));
            }
        }
    }

    private static Dictionary<string, SubscriptionMeta> Load()
    {
        try
        {
            return File.Exists(FilePath)
                ? JsonSerializer.Deserialize<Dictionary<string, SubscriptionMeta>>(File.ReadAllText(FilePath)) ?? []
                : [];
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            Logging.SaveLog("SubscriptionMetaStore", ex);
            return [];
        }
    }
}
