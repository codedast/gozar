package com.v2ray.ang.gozar.tg

import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.os.Build
import android.os.IBinder
import androidx.core.app.NotificationCompat
import androidx.core.app.ServiceCompat
import androidx.core.content.ContextCompat
import com.tencent.mmkv.MMKV
import com.v2ray.ang.R
import com.v2ray.ang.gozar.ui.GozarHomeActivity
import com.v2ray.ang.handler.AppLocaleManager
import com.v2ray.ang.helper.NotificationHelper

/** Settings for the Telegram helper route, kept in gozar's own store. */
object TgHelperPrefs {
    private val kv by lazy { MMKV.mmkvWithID("GOZAR_TG", MMKV.MULTI_PROCESS_MODE) }

    /** Random per-install secret so other apps on the phone cannot use the proxy by guessing it. */
    val secret: ByteArray
        get() {
            val hex = kv.decodeString("secret")
            if (hex != null && hex.length == 32) return hex.chunked(2).map { it.toInt(16).toByte() }.toByteArray()
            val s = TgWsProxy.newSecret()
            kv.encode("secret", s.joinToString("") { "%02x".format(it) })
            return s
        }

    var port: Int
        get() = kv.decodeInt("port", TgWsProxy.DEFAULT_PORT)
        set(v) { kv.encode("port", v) }

    /** The owner's deployed Worker (relay/gozar-telegram-worker.js); relays only to Telegram IPs. */
    const val BUILT_IN_WORKER = "gozar-tg.nimbus-lark-7431.workers.dev"

    /** The user's own Worker ("" when none). The built-in one is always tried first. */
    val customWorker: String
        get() = workers.firstOrNull { it != BUILT_IN_WORKER }.orEmpty()

    /** Saves the user's own Worker; "" removes it. Returns false when the address is not valid. */
    fun setCustomWorker(input: String): Boolean {
        val trimmed = input.trim()
        val normalized = if (trimmed.isEmpty()) "" else normalizeWorker(trimmed) ?: return false
        kv.encode("workers", normalized)
        return true
    }

    /**
     * Turns what a user pastes ("name.workers.dev", "https://name.workers.dev/", "wss://host:8443/apiws")
     * into "host" or "host:port"; null for anything that is not a plain https/wss host name.
     */
    fun normalizeWorker(input: String?): String? {
        var s = input?.trim().orEmpty()
        if (s.isEmpty()) return null
        if (!s.contains("://")) s = "https://$s"
        val uri = runCatching { java.net.URI(s) }.getOrNull() ?: return null
        val host = uri.host?.lowercase() ?: return null
        if (uri.scheme?.lowercase() !in setOf("https", "wss") || uri.userInfo != null) return null
        if (!host.contains('.') || host.any { !(it.isLetterOrDigit() || it == '-' || it == '.') }) return null
        if (host.all { it.isDigit() || it == '.' }) return null // IP literals are not Worker addresses
        return if (uri.port == -1 || uri.port == 443) host else "$host:${uri.port}"
    }

    /** Built-in Worker first, then any extra Worker domains. */
    var workers: List<String>
        get() = (listOf(BUILT_IN_WORKER) + kv.decodeString("workers").orEmpty().split(',').map { it.trim() }.filter { it.isNotEmpty() }).distinct()
        set(v) { kv.encode("workers", v.joinToString(",")) }

    val link: String get() = TgWsProxy.telegramLink(port, secret)
}

/**
 * Keeps the local Telegram-only proxy alive while it is needed. Owner decision: it stays on until
 * a VPN is connected (then it is not needed) or the user turns it off from its notification.
 */
class TgHelperService : Service() {
    private var proxy: TgWsProxy? = null
    private val handler = android.os.Handler(android.os.Looper.getMainLooper())
    private val watchdog = object : Runnable {
        override fun run() {
            if (proxy == null) return
            if (vpnConnected()) stopWithNotice(R.string.gz_tg_auto_stopped_vpn) else handler.postDelayed(this, CHECK_EVERY_MS)
        }
    }

    private fun vpnConnected(): Boolean {
        // gozar's own UID is excluded from its VPN (so pings bypass it) and the core runs in the
        // :daemon process, so neither activeNetwork nor CoreServiceManager sees it from here.
        // A VPN always brings up a tun interface, which every process can see.
        return runCatching {
            java.net.NetworkInterface.getNetworkInterfaces()?.toList().orEmpty().any { it.isUp && it.name.startsWith("tun") }
        }.getOrDefault(false)
    }

    private fun stopWithNotice(textRes: Int) {
        val ctx = AppLocaleManager.localizedContext(this)
        val open = PendingIntent.getActivity(this, 3, Intent(this, GozarHomeActivity::class.java), PendingIntent.FLAG_IMMUTABLE)
        val n = NotificationCompat.Builder(this, CHANNEL)
            .setSmallIcon(R.drawable.ic_stat_name)
            .setContentTitle(ctx.getString(R.string.gz_tg_auto_stopped))
            .setContentText(ctx.getString(textRes))
            .setContentIntent(open)
            .setAutoCancel(true)
            .build()
        runCatching { getSystemService(NotificationManager::class.java)?.notify(NOTIFY_ID + 1, n) }
        stopSelf()
    }

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (intent?.action == ACTION_STOP) {
            stopSelf()
            return START_NOT_STICKY
        }
        startInForeground()
        if (proxy == null) {
            proxy = runCatching { TgWsProxy(TgHelperPrefs.secret, TgHelperPrefs.port, TgHelperPrefs.workers).also { it.start() } }.getOrNull()
            running = proxy != null
            if (proxy == null) stopSelf() else handler.postDelayed(watchdog, CHECK_EVERY_MS)
        }
        return START_STICKY
    }

    override fun onDestroy() {
        handler.removeCallbacks(watchdog)
        proxy?.stop()
        proxy = null
        running = false
        super.onDestroy()
    }

    private fun startInForeground() {
        NotificationHelper.ensureNotificationChannel(this, CHANNEL, R.string.gz_tg_channel, NotificationManager.IMPORTANCE_LOW)
        val ctx = AppLocaleManager.localizedContext(this)
        val open = PendingIntent.getActivity(this, 1, Intent(this, GozarHomeActivity::class.java), PendingIntent.FLAG_IMMUTABLE)
        val stop = PendingIntent.getService(this, 2, Intent(this, TgHelperService::class.java).setAction(ACTION_STOP), PendingIntent.FLAG_IMMUTABLE)
        val n = NotificationCompat.Builder(this, CHANNEL)
            .setSmallIcon(R.drawable.ic_stat_name)
            .setContentTitle(ctx.getString(R.string.gz_tg_running))
            .setContentText(ctx.getString(R.string.gz_tg_running_desc))
            .setContentIntent(open)
            .addAction(0, ctx.getString(R.string.gz_tg_stop), stop)
            .setOngoing(true)
            .build()
        ServiceCompat.startForeground(
            this, NOTIFY_ID, n,
            if (Build.VERSION.SDK_INT >= 34) ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE else 0,
        )
    }

    companion object {
        private const val CHANNEL = "gozar_tg_helper"
        private const val NOTIFY_ID = 7302
        private const val ACTION_STOP = "gozar.tg.stop"
        private const val CHECK_EVERY_MS = 30_000L

        @Volatile var running = false
            private set

        fun start(context: Context) = ContextCompat.startForegroundService(context, Intent(context, TgHelperService::class.java))
        fun stop(context: Context) = context.startService(Intent(context, TgHelperService::class.java).setAction(ACTION_STOP))
    }
}
