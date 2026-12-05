using ServiceLib.Gozar;

namespace ServiceLib.Tests.Gozar;

public class ChannelFeedTests
{
    private static string Post(int id, string? text, bool media = false) => $"""
        <div class="tgme_widget_message_wrap js-widget_message_wrap"><div class="tgme_widget_message" data-post="gozartahrim/{id}">
        {(media ? "<a class=\"tgme_widget_message_photo_wrap\"></a>" : "")}
        {(text != null ? $"<div class=\"tgme_widget_message_text js-message_text\" dir=\"auto\">{text}</div>" : "")}
        <time datetime="2026-09-19T23:17:51+00:00" class="time">23:17</time></div></div>
        """;

    [Test]
    public async Task KeepsLastTen_OldestFirst()
    {
        var html = string.Concat(Enumerable.Range(1, 15).Select(i => Post(100 + i, $"msg {i}")));
        var posts = ChannelFeed.Parse(html);
        await posts.Count.Should().BeEqualTo(10);
        await posts[0].Id.Should().BeEqualTo(106L);
        await posts[^1].Url.Should().BeEqualTo("https://t.me/gozartahrim/115");
        await posts[^1].EpochSec.Should().BeEqualTo(1789859871L);
    }

    [Test]
    public async Task StripsMarkup_KeepsMediaOnly_DropsEmptyAndForeign()
    {
        var html = Post(1, "<b>hi</b><br/>&amp;<script>x</script>") + Post(2, null, media: true) + Post(3, null) + Post(4, "x").Replace("gozartahrim/4", "evil/4");
        var posts = ChannelFeed.Parse(html);
        await posts.Select(p => p.Id).ToList().Should().BeEquivalentTo(new List<long> { 1, 2 });
        await posts[0].Text.Should().BeEqualTo("hi\n&x");
        await posts[1].HasMedia.Should().BeTrue();
    }

    [Test]
    public async Task NewsState_NotifiesOnlyNewPosts()
    {
        var s = new NewsState();
        var first = s.Replace([new(1, 0, "a", false), new(2, 0, "b", false)], 1);
        await first.Count.Should().BeEqualTo(2);
        var again = s.Replace([new(1, 0, "a", false), new(2, 0, "b", false)], 2);
        await again.Count.Should().BeEqualTo(0);
        var next = s.Replace([new(2, 0, "b", false), new(3, 0, "c", false)], 3);
        await next.Select(p => p.Id).ToList().Should().BeEquivalentTo(new List<long> { 3 });
        await s.Unread.Should().BeEqualTo(2);
        s.MarkAllRead();
        await s.Unread.Should().BeEqualTo(0);
    }
}
