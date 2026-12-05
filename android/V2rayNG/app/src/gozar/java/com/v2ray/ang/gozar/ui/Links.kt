package com.v2ray.ang.gozar.ui

import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import androidx.core.net.toUri

/** Official gozartahrim Telegram destinations (docs/DECISIONS.md). */
enum class TgLink(val username: String) {
    CHANNEL("gozartahrim"),
    ADMIN("mehrzero"),
    BOT("gozartahrimbot");

    val httpsUrl: String get() = "https://t.me/$username"
    private val appUrl: String get() = "tg://resolve?domain=$username"

    /** Opens the Telegram app when installed, otherwise the https page in the browser. */
    fun open(context: Context) {
        val tg = Intent(Intent.ACTION_VIEW, appUrl.toUri()).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
        try {
            context.startActivity(tg)
        } catch (_: ActivityNotFoundException) {
            runCatching {
                context.startActivity(
                    Intent(Intent.ACTION_VIEW, httpsUrl.toUri()).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                )
            }
        }
    }
}
