package com.v2ray.ang.gozar.ui

import com.tencent.mmkv.MMKV
import com.v2ray.ang.gozar.GozarPolicy

enum class ThemeMode { SYSTEM, LIGHT, DARK }

/**
 * gozar-only UI preferences. Kept apart from upstream settings so upstream
 * merges never collide with these keys.
 */
object GozarPrefs {
    private val kv by lazy { MMKV.mmkvWithID(GozarPolicy.GOZAR_UI_STORE, MMKV.MULTI_PROCESS_MODE) }

    var themeMode: ThemeMode
        get() = runCatching { ThemeMode.valueOf(kv.decodeString("theme_mode", ThemeMode.SYSTEM.name)!!) }
            .getOrDefault(ThemeMode.SYSTEM)
        set(value) { kv.encode("theme_mode", value.name) }

    /** Owner decision: the server menu defaults to "Auto". */
    var autoSelect: Boolean
        get() = kv.decodeBool("auto_select", true)
        set(value) { kv.encode("auto_select", value) }

    var guideSeen: Boolean
        get() = kv.decodeBool("guide_seen", false)
        set(value) { kv.encode("guide_seen", value) }

    var technicalMode: Boolean
        get() = kv.decodeBool(GozarPolicy.KEY_TECHNICAL_MODE, false)
        set(value) { kv.encode(GozarPolicy.KEY_TECHNICAL_MODE, value) }

    /** Iranian sites direct (not through the server). User choice; default on. */
    var iranDirect: Boolean
        get() = kv.decodeBool("iran_direct", true)
        set(value) { kv.encode("iran_direct", value) }

    /** Whether the routing preset matching [iranDirect] has been written at least once. */
    var routingApplied: Boolean
        get() = kv.decodeBool("routing_applied", false)
        set(value) { kv.encode("routing_applied", value) }

    /** Notification permission is asked after the first successful connection, not at first launch. */
    var notificationsAsked: Boolean
        get() = kv.decodeBool("notifications_asked", false)
        set(value) { kv.encode("notifications_asked", value) }

    var lastSwitchAtMs: Long
        get() = kv.decodeLong("last_switch_at", 0L)
        set(value) { kv.encode("last_switch_at", value) }

    /** Returns true only the first time; used to default the UI to Persian once. */
    fun consumeLocaleDefault(): Boolean {
        if (kv.decodeBool("locale_defaulted_v2", false)) return false
        kv.encode("locale_defaulted_v2", true)
        return true
    }
}
