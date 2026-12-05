package com.v2ray.ang.gozar.news

import android.text.Html

/** One post of the public channel, as shown on t.me/s/<channel>. Text is plain (HTML removed). */
data class ChannelPost(
    val id: Long,
    val epochSec: Long,
    val text: String,
    val hasMedia: Boolean,
) {
    val url: String get() = "https://t.me/${ChannelFeed.CHANNEL}/$id"
}

/**
 * Reads the channel's public web preview. No bot or server is involved (owner decision);
 * the page is fetched through the connected tunnel because t.me is filtered in Iran.
 */
object ChannelFeed {
    const val CHANNEL = "gozartahrim"
    const val URL = "https://t.me/s/$CHANNEL"
    const val KEEP = 10
    private const val MAX_TEXT = 4000

    private val block = Regex("""<div class="tgme_widget_message_wrap.*?(?=<div class="tgme_widget_message_wrap|\z)""", RegexOption.DOT_MATCHES_ALL)
    private val postId = Regex("""data-post="$CHANNEL/(\d+)"""")
    private val time = Regex("""<time[^>]*datetime="([^"]+)"""")
    private val textDiv = Regex("""<div class="tgme_widget_message_text[^"]*"[^>]*>(.*?)</div>""", RegexOption.DOT_MATCHES_ALL)
    private val media = Regex("""tgme_widget_message_(photo_wrap|video|document|roundvideo|voice)""")

    /** Newest [KEEP] posts, oldest first. Untrusted input: only plain text is kept. */
    fun parse(html: String, htmlToText: (String) -> String = ::defaultToText): List<ChannelPost> =
        block.findAll(html).mapNotNull { m ->
            val b = m.value
            val id = postId.find(b)?.groupValues?.get(1)?.toLongOrNull() ?: return@mapNotNull null
            val text = textDiv.find(b)?.groupValues?.get(1)?.let(htmlToText)?.trim().orEmpty().take(MAX_TEXT)
            val hasMedia = media.containsMatchIn(b)
            if (text.isEmpty() && !hasMedia) return@mapNotNull null
            ChannelPost(id, time.find(b)?.groupValues?.get(1)?.let(::parseIso) ?: 0, text, hasMedia)
        }.distinctBy { it.id }.sortedBy { it.id }.toList().takeLast(KEEP)

    /** ISO-8601 with offset, e.g. 2026-09-19T23:17:51+00:00. */
    fun parseIso(s: String): Long? = runCatching { java.time.OffsetDateTime.parse(s).toEpochSecond() }.getOrNull()

    private fun defaultToText(fragment: String): String =
        Html.fromHtml(fragment.replace("<br/>", "\n").replace("<br>", "\n"), Html.FROM_HTML_MODE_LEGACY).toString()
}
