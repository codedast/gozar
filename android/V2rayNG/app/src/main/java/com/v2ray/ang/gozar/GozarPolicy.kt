package com.v2ray.ang.gozar

import com.tencent.mmkv.MMKV
import com.v2ray.ang.BuildConfig

/**
 * Product rules for the gozar distribution (docs/DECISIONS.md). Upstream flavors keep
 * upstream behaviour. These are client-side restrictions only: they make copying configs
 * harder in the official app, they cannot stop a rooted device or a modified build.
 */
object GozarPolicy {
    private val isGozar: Boolean get() = BuildConfig.DISTRIBUTION == "gozar"

    /** Share/QR/clipboard/backup export of configs and subscription links. */
    val configExportAllowed: Boolean get() = !isGozar

    /** Viewing/editing credentials of servers that came from a subscription. */
    val subscriptionServerEditAllowed: Boolean get() = !isGozar

    /** Upstream v2rayNG update checker and promotion link. */
    val upstreamLinksAllowed: Boolean get() = !isGozar

    /**
     * Routing, geo assets and the full core settings. In gozar they are hidden unless the
     * customer turns on "technical mode" (meant to be used with support guidance).
     */
    val technicalSettingsVisible: Boolean
        get() = !isGozar || MMKV.mmkvWithID(GOZAR_UI_STORE, MMKV.MULTI_PROCESS_MODE).decodeBool(KEY_TECHNICAL_MODE, false)

    const val GOZAR_UI_STORE = "GOZAR_UI"
    const val KEY_TECHNICAL_MODE = "technical_mode"
}
