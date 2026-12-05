package com.v2ray.ang.gozar

import android.util.Base64

/**
 * Service-declared subscription info taken from response headers
 * (`subscription-userinfo`, `profile-title`, `profile-update-interval`).
 * Null means the server did not declare the value; it is never inferred.
 */
data class SubscriptionMeta(
    val uploadBytes: Long? = null,
    val downloadBytes: Long? = null,
    val totalBytes: Long? = null,
    /** Unix seconds; null when absent or 0. */
    val expireEpochSec: Long? = null,
    val title: String? = null,
    /** Server-suggested refresh interval in hours, clamped to [MIN_INTERVAL_H, MAX_INTERVAL_H]. */
    val updateIntervalHours: Int? = null,
    /** Local time (ms) of the successful fetch these values came from. */
    val fetchedAtMs: Long = 0,
) {
    val usedBytes: Long?
        get() = if (uploadBytes == null && downloadBytes == null) null else (uploadBytes ?: 0) + (downloadBytes ?: 0)

    companion object {
        const val MIN_INTERVAL_H = 1
        const val MAX_INTERVAL_H = 24 * 7
        private const val MAX_TITLE_LEN = 64

        fun fromHeaders(headers: Map<String, String>, fetchedAtMs: Long): SubscriptionMeta {
            val info = parseUserInfo(headers["subscription-userinfo"])
            return SubscriptionMeta(
                uploadBytes = info["upload"],
                downloadBytes = info["download"],
                totalBytes = info["total"],
                expireEpochSec = info["expire"]?.takeIf { it > 0 },
                title = parseTitle(headers["profile-title"]),
                updateIntervalHours = headers["profile-update-interval"]?.trim()?.toDoubleOrNull()
                    ?.takeIf { it.isFinite() && it > 0 }
                    ?.let { it.toInt().coerceIn(MIN_INTERVAL_H, MAX_INTERVAL_H) },
                fetchedAtMs = fetchedAtMs,
            )
        }

        /** `upload=1; download=2; total=3; expire=4` — tolerant of spacing, case and decimals. */
        fun parseUserInfo(value: String?): Map<String, Long> {
            if (value.isNullOrBlank()) return emptyMap()
            return value.split(';', ',').mapNotNull { part ->
                val kv = part.split('=', limit = 2)
                if (kv.size != 2) return@mapNotNull null
                val n = kv[1].trim().toDoubleOrNull()?.takeIf { it.isFinite() && it >= 0 } ?: return@mapNotNull null
                kv[0].trim().lowercase() to n.toLong()
            }.toMap()
        }

        /** Plain text or `base64:<data>`; control characters stripped, length capped. */
        fun parseTitle(value: String?): String? {
            if (value.isNullOrBlank()) return null
            val raw = value.trim()
            val decoded = if (raw.startsWith("base64:", ignoreCase = true)) {
                runCatching { String(Base64.decode(raw.substring(7), Base64.DEFAULT), Charsets.UTF_8) }.getOrNull()
            } else raw
            return decoded?.filter { !it.isISOControl() }?.trim()?.take(MAX_TITLE_LEN)?.ifEmpty { null }
        }
    }
}
