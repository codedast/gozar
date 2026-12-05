package com.v2ray.ang.gozar.news

import android.Manifest
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Build
import androidx.core.app.NotificationCompat
import androidx.core.app.NotificationManagerCompat
import androidx.core.content.ContextCompat
import androidx.work.CoroutineWorker
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.PeriodicWorkRequestBuilder
import androidx.work.WorkManager
import androidx.work.WorkerParameters
import com.tencent.mmkv.MMKV
import com.v2ray.ang.R
import com.v2ray.ang.dto.UrlContentRequest
import com.v2ray.ang.gozar.ui.GozarHomeActivity
import com.v2ray.ang.handler.AppLocaleManager
import com.v2ray.ang.handler.SettingsManager
import com.v2ray.ang.helper.NotificationHelper
import com.v2ray.ang.util.HttpUtil
import com.v2ray.ang.util.JsonUtil
import com.v2ray.ang.util.LogUtil
import java.net.InetSocketAddress
import java.net.Socket
import java.util.concurrent.TimeUnit

/** Last channel posts plus "already notified" and "read" marks, kept separately (spec). */
object NewsStore {
    private val kv by lazy { MMKV.mmkvWithID("GOZAR_NEWS", MMKV.MULTI_PROCESS_MODE) }

    fun posts(): List<ChannelPost> =
        kv.decodeString("posts")?.let { JsonUtil.fromJsonSafe(it, Array<ChannelPost>::class.java)?.toList() }.orEmpty()

    var notifiedMaxId: Long
        get() = kv.decodeLong("notified_max", -1)
        set(v) { kv.encode("notified_max", v) }

    var readMaxId: Long
        get() = kv.decodeLong("read_max", -1)
        set(v) { kv.encode("read_max", v) }

    var lastSyncMs: Long
        get() = kv.decodeLong("last_sync", 0)
        set(v) { kv.encode("last_sync", v) }

    fun unreadCount(): Int = posts().count { it.id > readMaxId }

    fun markAllRead() {
        posts().maxOfOrNull { it.id }?.let { readMaxId = it }
    }

    /** Saves a fresh list and returns the posts that were never notified before. */
    fun replace(fresh: List<ChannelPost>): List<ChannelPost> {
        if (fresh.isEmpty()) return emptyList()
        kv.encode("posts", JsonUtil.toJson(fresh))
        lastSyncMs = System.currentTimeMillis()
        val firstSync = notifiedMaxId < 0
        val newOnes = if (firstSync) fresh else fresh.filter { it.id > notifiedMaxId }
        notifiedMaxId = maxOf(notifiedMaxId, fresh.maxOf { it.id })
        return newOnes
    }
}

/**
 * Fetches the channel through the running tunnel's local HTTP proxy. The app's own traffic
 * bypasses the VPN, and t.me is filtered in Iran, so the proxy port is used explicitly; when it
 * is not listening the VPN is off and nothing is fetched (no news notifications while off).
 */
object NewsSync {
    private const val CHANNEL_ID = "gozar_news"
    private const val NOTIFY_ID = 7301
    private const val WORK = "gozar_news_sync"
    const val EXTRA_OPEN_NEWS = "gozar.open_news"

    suspend fun syncNow(context: Context): Boolean {
        val port = SettingsManager.getHttpPort()
        if (!isListening(port)) return false
        return try {
            val html = HttpUtil.getUrlContentWithUserAgent(UrlContentRequest(url = ChannelFeed.URL, timeout = 20000, httpPort = port))
            val posts = ChannelFeed.parse(html)
            val newOnes = NewsStore.replace(posts)
            if (newOnes.isNotEmpty()) notify(context, newOnes, firstSync = newOnes.size == posts.size && posts.size > 1)
            posts.isNotEmpty()
        } catch (e: Exception) {
            LogUtil.w(message = "News sync failed: ${e.javaClass.simpleName}")
            false
        }
    }

    /** Periodic check (WorkManager minimum 15 min); it only does work while the tunnel runs. */
    fun schedule(context: Context) {
        WorkManager.getInstance(context).enqueueUniquePeriodicWork(
            WORK,
            ExistingPeriodicWorkPolicy.KEEP,
            PeriodicWorkRequestBuilder<Worker>(15, TimeUnit.MINUTES).build(),
        )
    }

    private fun isListening(port: Int): Boolean = runCatching {
        Socket().use { it.connect(InetSocketAddress("127.0.0.1", port), 300) }
    }.isSuccess

    private fun notify(context: Context, posts: List<ChannelPost>, firstSync: Boolean) {
        if (Build.VERSION.SDK_INT >= 33 &&
            ContextCompat.checkSelfPermission(context, Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED
        ) return // denied notifications never affect the VPN
        NotificationHelper.ensureNotificationChannel(context, CHANNEL_ID, R.string.gz_news_channel, NotificationManager.IMPORTANCE_DEFAULT)
        val ctx = AppLocaleManager.localizedContext(context)
        val latest = posts.last()
        val intent = Intent(context, GozarHomeActivity::class.java)
            .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TOP)
            .putExtra(EXTRA_OPEN_NEWS, latest.id)
        val pi = PendingIntent.getActivity(context, NOTIFY_ID, intent, PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE)
        val title = if (firstSync || posts.size > 1) ctx.getString(R.string.gz_news_many, posts.size) else ctx.getString(R.string.gz_news_one)
        val body = latest.text.ifBlank { ctx.getString(R.string.gz_news_media_only) }.take(300)
        val n = NotificationCompat.Builder(context, CHANNEL_ID)
            .setSmallIcon(R.drawable.ic_stat_name)
            .setContentTitle(title)
            .setContentText(body)
            .setStyle(NotificationCompat.BigTextStyle().bigText(body))
            .setContentIntent(pi)
            .setAutoCancel(true)
            .build()
        runCatching { NotificationManagerCompat.from(context).notify(NOTIFY_ID, n) }
    }

    class Worker(context: Context, params: WorkerParameters) : CoroutineWorker(context, params) {
        override suspend fun doWork(): Result {
            syncNow(applicationContext)
            return Result.success()
        }
    }
}
