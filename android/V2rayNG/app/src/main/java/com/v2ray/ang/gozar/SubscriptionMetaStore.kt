package com.v2ray.ang.gozar

import com.tencent.mmkv.MMKV
import com.v2ray.ang.util.JsonUtil

/** Persists [SubscriptionMeta] per subscription ID, only after a successful fetch and parse. */
object SubscriptionMetaStore {
    private val storage by lazy { MMKV.mmkvWithID("GOZAR_SUB_META", MMKV.MULTI_PROCESS_MODE) }

    fun save(subId: String, meta: SubscriptionMeta) {
        storage.encode(subId, JsonUtil.toJson(meta))
    }

    fun get(subId: String): SubscriptionMeta? =
        storage.decodeString(subId)?.let { JsonUtil.fromJsonSafe(it, SubscriptionMeta::class.java) }

    fun remove(subId: String) {
        storage.removeValueForKey(subId)
    }
}
