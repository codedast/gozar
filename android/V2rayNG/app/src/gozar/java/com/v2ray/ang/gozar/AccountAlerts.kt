package com.v2ray.ang.gozar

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
import androidx.core.net.toUri
import androidx.work.CoroutineWorker
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.PeriodicWorkRequestBuilder
import androidx.work.WorkManager
import androidx.work.WorkerParameters
import com.tencent.mmkv.MMKV
import com.v2ray.ang.R
import com.v2ray.ang.handler.AppLocaleManager
import com.v2ray.ang.handler.MmkvManager
import com.v2ray.ang.helper.NotificationHelper
import java.util.concurrent.TimeUnit

/**
 * Owner decision: warn before a subscription runs out (3 days left, or 90% of the data used) and
 * when it has run out, once per event, with a "Renew" action that opens the shop bot.
 */
object AccountAlerts {
    enum class Kind(val title: Int, val body: Int) {
        EXPIRES_SOON(R.string.gz_alert_expiring, R.string.gz_alert_expiring_body),
        EXPIRED(R.string.gz_alert_expired, R.string.gz_alert_expired_body),
        QUOTA_LOW(R.string.gz_alert_quota_low, R.string.gz_alert_quota_low_body),
        QUOTA_USED(R.string.gz_alert_quota_used, R.string.gz_alert_quota_used_body),
    }

    /** One alert with a key that identifies the event (a renewal changes the key, so it can fire again). */
    data class Alert(val kind: Kind, val key: String, val daysLeft: Long = 0, val percentUsed: Int = 0)

    const val SOON_DAYS = 3L
    const val QUOTA_WARN_FRACTION = 0.9
    private const val DAY_MS = 24L * 60 * 60 * 1000

    /** The most important alert not yet sent for this subscription, or null. Pure; unit-tested. */
    fun due(meta: SubscriptionMeta?, nowMs: Long, sent: Set<String>): Alert? {
        meta ?: return null
        val candidates = buildList {
            meta.expireEpochSec?.let { exp ->
                val left = exp * 1000 - nowMs
                when {
                    left <= 0 -> add(Alert(Kind.EXPIRED, "expired:$exp"))
                    left <= SOON_DAYS * DAY_MS -> add(Alert(Kind.EXPIRES_SOON, "soon:$exp", daysLeft = (left + DAY_MS - 1) / DAY_MS))
                }
            }
            val used = meta.usedBytes
            val total = meta.totalBytes
            if (used != null && total != null && total > 0) {
                val fraction = used.toDouble() / total
                when {
                    fraction >= 1.0 -> add(Alert(Kind.QUOTA_USED, "used:$total"))
                    fraction >= QUOTA_WARN_FRACTION -> add(Alert(Kind.QUOTA_LOW, "low:$total", percentUsed = (fraction * 100).toInt()))
                }
            }
        }
        return candidates.firstOrNull { it.key !in sent }
    }

    private val store by lazy { MMKV.mmkvWithID("GOZAR_ALERTS", MMKV.MULTI_PROCESS_MODE) }
    private const val CHANNEL_ID = "gozar_account"
    private const val NOTIFY_BASE = 7400
    private const val WORK = "gozar_account_alerts"

    /** Checks every subscription's last known figures and posts what is due. */
    fun check(context: Context) {
        val now = System.currentTimeMillis()
        MmkvManager.decodeSubscriptions().forEachIndexed { i, sub ->
            val sent = store.decodeStringSet(sub.guid).orEmpty()
            val alert = due(SubscriptionMetaStore.get(sub.guid), now, sent) ?: return@forEachIndexed
            if (notify(context, alert, NOTIFY_BASE + i)) store.encode(sub.guid, sent + alert.key)
        }
    }

    fun schedule(context: Context) {
        WorkManager.getInstance(context).enqueueUniquePeriodicWork(
            WORK, ExistingPeriodicWorkPolicy.KEEP, PeriodicWorkRequestBuilder<Worker>(6, TimeUnit.HOURS).build(),
        )
    }

    private fun notify(context: Context, alert: Alert, id: Int): Boolean {
        if (Build.VERSION.SDK_INT >= 33 &&
            ContextCompat.checkSelfPermission(context, Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED
        ) return false // not marked as sent: it is shown once notifications are allowed
        NotificationHelper.ensureNotificationChannel(context, CHANNEL_ID, R.string.gz_alert_channel, NotificationManager.IMPORTANCE_DEFAULT)
        val ctx = AppLocaleManager.localizedContext(context)
        val body = when (alert.kind) {
            Kind.EXPIRES_SOON -> ctx.getString(alert.kind.body, alert.daysLeft.toInt())
            Kind.QUOTA_LOW -> ctx.getString(alert.kind.body, alert.percentUsed)
            else -> ctx.getString(alert.kind.body)
        }
        val openApp = PendingIntent.getActivity(
            context, id, Intent(context, com.v2ray.ang.gozar.ui.GozarHomeActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK),
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT,
        )
        val renew = PendingIntent.getActivity(
            context, id + 50, Intent(Intent.ACTION_VIEW, "https://t.me/gozartahrimbot".toUri()).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK),
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT,
        )
        val n = NotificationCompat.Builder(context, CHANNEL_ID)
            .setSmallIcon(R.drawable.ic_stat_name)
            .setContentTitle(ctx.getString(alert.kind.title))
            .setContentText(body)
            .setStyle(NotificationCompat.BigTextStyle().bigText(body))
            .setContentIntent(openApp)
            .addAction(0, ctx.getString(R.string.gz_fix_renew), renew)
            .setAutoCancel(true)
            .build()
        return runCatching { NotificationManagerCompat.from(context).notify(id, n) }.isSuccess
    }

    class Worker(context: Context, params: WorkerParameters) : CoroutineWorker(context, params) {
        override suspend fun doWork(): Result {
            check(applicationContext)
            return Result.success()
        }
    }
}
