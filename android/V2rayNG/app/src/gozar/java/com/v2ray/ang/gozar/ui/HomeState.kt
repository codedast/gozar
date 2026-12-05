package com.v2ray.ang.gozar.ui

import com.v2ray.ang.gozar.SubscriptionMeta
import java.text.NumberFormat
import java.util.Locale

/** Connection lifecycle as shown to the customer. "Connected" is only reached after a real check. */
sealed interface ConnState {
    data object Disconnected : ConnState
    /** Auto-select is testing servers before connecting. */
    data object Selecting : ConnState
    data object Connecting : ConnState
    data object Verifying : ConnState
    data class Connected(val delayMillis: Long) : ConnState
    data object NoInternet : ConnState
    data object Disconnecting : ConnState
    data class Error(val message: String?) : ConnState
}

data class ServerOption(val guid: String, val name: String, val detail: String)

data class SubscriptionCard(
    val id: String,
    val title: String,
    val lastUpdatedMs: Long,
    val meta: SubscriptionMeta?,
    val servers: List<ServerOption>,
)

data class HomeUiState(
    val loaded: Boolean = false,
    val conn: ConnState = ConnState.Disconnected,
    val selectedGuid: String? = null,
    val selectedName: String? = null,
    val primary: SubscriptionCard? = null,
    val otherSubscriptionCount: Int = 0,
    val refreshing: Boolean = false,
    val adding: Boolean = false,
    val autoSelect: Boolean = false,
    val themeMode: ThemeMode = ThemeMode.SYSTEM,
    val technicalMode: Boolean = false,
    val iranDirect: Boolean = true,
    val news: List<com.v2ray.ang.gozar.news.ChannelPost> = emptyList(),
    val newsUnread: Int = 0,
    val newsSyncedMs: Long = 0,
    /** TCP connect time to the selected server, measured outside the tunnel; null if unknown. */
    val rawPingMs: Long? = null,
    /** Why the last connect attempt failed; drives the plain-language problem card. */
    val lastFailure: Failure? = null,
    /** Device has a usable network of its own (checked outside the tunnel). */
    val deviceOnline: Boolean = true,
    /** "Connect when the phone starts" (upstream start-on-boot pref). */
    val startOnBoot: Boolean = false,
    /** Number of apps that bypass the VPN (simple per-app list). */
    val bypassAppCount: Int = 0,
    /** The Telegram helper route is running (shown as a dot on its top-bar button). */
    val telegramHelperOn: Boolean = false,
) {
    /** True while the tunnel service runs, whatever the reachability check says. */
    val isRunning: Boolean
        get() = conn is ConnState.Connected || conn is ConnState.Verifying || conn is ConnState.NoInternet
}

/** Usage figures derived only from what the service declared. */
sealed interface Usage {
    data object Unknown : Usage
    data class NoCap(val usedBytes: Long) : Usage
    data class Capped(val usedBytes: Long, val totalBytes: Long) : Usage {
        val fraction: Float get() = (usedBytes.toDouble() / totalBytes).coerceIn(0.0, 1.0).toFloat()
        val overCap: Boolean get() = usedBytes > totalBytes
    }
}

sealed interface Expiry {
    data object Unknown : Expiry
    data class Expired(val epochSec: Long) : Expiry
    data class Today(val epochSec: Long) : Expiry
    data class InDays(val days: Long, val epochSec: Long) : Expiry
}

object HomeFormat {
    private const val DAY_MS = 24L * 60 * 60 * 1000

    fun usage(meta: SubscriptionMeta?): Usage {
        val used = meta?.usedBytes ?: return Usage.Unknown
        val total = meta.totalBytes
        // Absent or 0 total: the panel contract is unknown, so neither "unlimited" nor "exhausted" is claimed.
        return if (total == null || total <= 0) Usage.NoCap(used) else Usage.Capped(used, total)
    }

    fun expiry(meta: SubscriptionMeta?, nowMs: Long): Expiry {
        val exp = meta?.expireEpochSec ?: return Expiry.Unknown
        val remainingMs = exp * 1000 - nowMs
        return when {
            remainingMs <= 0 -> Expiry.Expired(exp)
            remainingMs < DAY_MS -> Expiry.Today(exp)
            else -> Expiry.InDays(remainingMs / DAY_MS, exp)
        }
    }

    /** Binary units with at most one decimal, digits localized (e.g. ۱٫۵ GB in Persian). */
    fun bytes(value: Long, locale: Locale): String {
        val units = arrayOf("B", "KB", "MB", "GB", "TB")
        var v = value.toDouble()
        var i = 0
        while (v >= 1024 && i < units.lastIndex) {
            v /= 1024
            i++
        }
        val nf = NumberFormat.getNumberInstance(locale).apply {
            maximumFractionDigits = if (i == 0) 0 else 1
            minimumFractionDigits = 0
        }
        return "${nf.format(v)} ${units[i]}"
    }
}
