package com.v2ray.ang.gozar.tg

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class WorkerAddressTest {
    @Test
    fun acceptsCommonForms() {
        assertEquals("my-relay.workers.dev", TgHelperPrefs.normalizeWorker("my-relay.workers.dev"))
        assertEquals("my-relay.workers.dev", TgHelperPrefs.normalizeWorker("  https://My-Relay.Workers.dev/  "))
        assertEquals("relay.example.com", TgHelperPrefs.normalizeWorker("wss://relay.example.com/apiws"))
        assertEquals("relay.example.com:8443", TgHelperPrefs.normalizeWorker("https://relay.example.com:8443"))
    }

    @Test
    fun rejectsInvalidOrUnsafe() {
        listOf("", "not a host", "http://plain-http.example.com", "ftp://relay.example.com",
            "https://user:pass@relay.example.com", "https://127.0.0.1", "localhost").forEach {
            assertNull(it, TgHelperPrefs.normalizeWorker(it))
        }
    }
}
