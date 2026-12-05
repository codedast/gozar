package com.v2ray.ang.gozar.news

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class ChannelFeedTest {
    private fun post(id: Int, text: String?, media: Boolean = false) = """
        <div class="tgme_widget_message_wrap js-widget_message_wrap"><div class="tgme_widget_message" data-post="gozartahrim/$id">
        ${if (media) "<a class=\"tgme_widget_message_photo_wrap\"></a>" else ""}
        ${if (text != null) "<div class=\"tgme_widget_message_text js-message_text\" dir=\"auto\">$text</div>" else ""}
        <time datetime="2026-09-19T23:17:51+00:00" class="time">23:17</time></div></div>
    """

    private val plain: (String) -> String = { it.replace("<br/>", "\n").replace(Regex("<[^>]+>"), "") }

    @Test
    fun keepsLastTenOldestFirst() {
        val html = (1..15).joinToString("") { post(100 + it, "msg $it") }
        val posts = ChannelFeed.parse(html, plain)
        assertEquals(10, posts.size)
        assertEquals(106L, posts.first().id)
        assertEquals(115L, posts.last().id)
        assertEquals("https://t.me/gozartahrim/115", posts.last().url)
        assertEquals(1789859871L, posts.last().epochSec)
    }

    @Test
    fun stripsMarkupAndKeepsMediaOnlyPosts() {
        val posts = ChannelFeed.parse(post(1, "<b>hi</b><br/><a href=\"x\">link</a><script>x</script>") + post(2, null, media = true) + post(3, null), plain)
        assertEquals(listOf(1L, 2L), posts.map { it.id })
        assertEquals("hi\nlinkx", posts[0].text)
        assertTrue(posts[1].hasMedia)
    }

    @Test
    fun ignoresOtherChannelsAndGarbage() {
        val other = post(9, "x").replace("gozartahrim/9", "evil/9")
        assertEquals(0, ChannelFeed.parse(other + "<html>not a feed</html>", plain).size)
    }
}
