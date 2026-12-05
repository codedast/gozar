using System.Globalization;

namespace ServiceLib.Gozar;

/// <summary>One post from the public channel preview; text is plain (markup removed).</summary>
public sealed record ChannelPost(long Id, long EpochSec, string Text, bool HasMedia)
{
    [JsonIgnore]
    public string Url => $"https://t.me/{ChannelFeed.Channel}/{Id}";
}

/// <summary>
/// Reads t.me/s/&lt;channel&gt; (no bot or server; owner decision). Fetched through gozar's own
/// local proxy because t.me is filtered in Iran; only while connected. Same rules as Android.
/// </summary>
public static class ChannelFeed
{
    public const string Channel = "gozartahrim";
    public const string Url = "https://t.me/s/" + Channel;
    public const int Keep = 10;
    private const int MaxText = 4000;

    private static readonly Regex Block = new(@"<div class=""tgme_widget_message_wrap.*?(?=<div class=""tgme_widget_message_wrap|\z)", RegexOptions.Singleline);
    private static readonly Regex PostId = new(@"data-post=""" + Channel + @"/(\d+)""");
    private static readonly Regex Time = new(@"<time[^>]*datetime=""([^""]+)""");
    private static readonly Regex TextDiv = new(@"<div class=""tgme_widget_message_text[^""]*""[^>]*>(.*?)</div>", RegexOptions.Singleline);
    private static readonly Regex Media = new(@"tgme_widget_message_(photo_wrap|video|document|roundvideo|voice)");
    private static readonly Regex Tags = new("<[^>]+>");

    /// <summary>Newest <see cref="Keep"/> posts, oldest first. Untrusted input: only plain text is kept.</summary>
    public static List<ChannelPost> Parse(string html)
    {
        var posts = new List<ChannelPost>();
        foreach (Match m in Block.Matches(html))
        {
            var b = m.Value;
            var idM = PostId.Match(b);
            if (!idM.Success || !long.TryParse(idM.Groups[1].Value, out var id))
            {
                continue;
            }
            var textM = TextDiv.Match(b);
            var text = textM.Success ? ToText(textM.Groups[1].Value) : "";
            if (text.Length > MaxText)
            {
                text = text[..MaxText];
            }
            var hasMedia = Media.IsMatch(b);
            if (text.Length == 0 && !hasMedia)
            {
                continue;
            }
            var timeM = Time.Match(b);
            long epoch = 0;
            if (timeM.Success && DateTimeOffset.TryParse(timeM.Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            {
                epoch = dt.ToUnixTimeSeconds();
            }
            posts.Add(new ChannelPost(id, epoch, text, hasMedia));
        }
        return posts.DistinctBy(p => p.Id).OrderBy(p => p.Id).TakeLast(Keep).ToList();
    }

    private static string ToText(string fragment)
    {
        var s = fragment.Replace("<br/>", "\n").Replace("<br>", "\n");
        s = Tags.Replace(s, "");
        return WebUtility.HtmlDecode(s).Trim();
    }
}

/// <summary>Last posts plus separate "notified" and "read" marks (spec: kept apart).</summary>
public sealed class NewsState
{
    public List<ChannelPost> Posts { get; set; } = [];
    public long NotifiedMaxId { get; set; } = -1;
    public long ReadMaxId { get; set; } = -1;
    public long LastSyncMs { get; set; }

    [JsonIgnore]
    public int Unread => Posts.Count(p => p.Id > ReadMaxId);

    /// <summary>Stores a fresh list; returns posts never notified before (all of them on first sync).</summary>
    public List<ChannelPost> Replace(List<ChannelPost> fresh, long nowMs)
    {
        if (fresh.Count == 0)
        {
            return [];
        }
        Posts = fresh;
        LastSyncMs = nowMs;
        var newOnes = NotifiedMaxId < 0 ? fresh : fresh.Where(p => p.Id > NotifiedMaxId).ToList();
        NotifiedMaxId = Math.Max(NotifiedMaxId, fresh.Max(p => p.Id));
        return newOnes;
    }

    public void MarkAllRead()
    {
        if (Posts.Count > 0)
        {
            ReadMaxId = Posts.Max(p => p.Id);
        }
    }

    private static string FilePath => Utils.GetConfigPath("gozar_news.json");

    public static NewsState Load()
    {
        try
        {
            return File.Exists(FilePath) ? JsonSerializer.Deserialize<NewsState>(File.ReadAllText(FilePath)) ?? new() : new();
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return new();
        }
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch (IOException ex)
        {
            Logging.SaveLog("NewsState", ex);
        }
    }
}
