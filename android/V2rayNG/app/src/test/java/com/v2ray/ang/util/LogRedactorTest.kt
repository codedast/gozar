package com.v2ray.ang.util

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Test

class LogRedactorTest {
    @Test
    fun redactsSubscriptionUrl() {
        val out = LogRedactor.redact("fetch https://sub.example.com/abc/token/#name failed")
        assertEquals("fetch https://<redacted> failed", out)
    }

    @Test
    fun redactsShareLinkAndUuid() {
        val id = "9edfeef4-8962-4974-970f-3d5eafa98438"
        val out = LogRedactor.redact("vless://$id@host:443?type=ws and user $id")
        assertFalse(out.contains(id))
        assertFalse(out.contains("host:443"))
        assertEquals("vless://<redacted> and user <uuid>", out)
    }

    @Test
    fun keepsPlainText() {
        assertEquals("Subscription updated: 5 configs", LogRedactor.redact("Subscription updated: 5 configs"))
    }
}
