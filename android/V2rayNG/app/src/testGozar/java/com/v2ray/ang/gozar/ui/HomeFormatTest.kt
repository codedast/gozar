package com.v2ray.ang.gozar.ui

import com.v2ray.ang.gozar.SubscriptionMeta
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import java.util.Locale

class HomeFormatTest {
    private val day = 24L * 60 * 60 * 1000

    @Test
    fun usageStates() {
        assertEquals(Usage.Unknown, HomeFormat.usage(null))
        assertEquals(Usage.Unknown, HomeFormat.usage(SubscriptionMeta(totalBytes = 10)))
        assertEquals(Usage.NoCap(5), HomeFormat.usage(SubscriptionMeta(uploadBytes = 2, downloadBytes = 3)))
        assertEquals(Usage.NoCap(5), HomeFormat.usage(SubscriptionMeta(uploadBytes = 2, downloadBytes = 3, totalBytes = 0)))
        val capped = HomeFormat.usage(SubscriptionMeta(downloadBytes = 150, totalBytes = 100)) as Usage.Capped
        assertTrue(capped.overCap)
        assertEquals(1f, capped.fraction)
    }

    @Test
    fun expiryStates() {
        val now = 1_000_000_000_000L
        assertEquals(Expiry.Unknown, HomeFormat.expiry(SubscriptionMeta(), now))
        assertEquals(Expiry.Expired(now / 1000 - 10), HomeFormat.expiry(SubscriptionMeta(expireEpochSec = now / 1000 - 10), now))
        assertEquals(Expiry.Today(now / 1000 + 3600), HomeFormat.expiry(SubscriptionMeta(expireEpochSec = now / 1000 + 3600), now))
        val in3 = (now + 3 * day + 5000) / 1000
        assertEquals(Expiry.InDays(3, in3), HomeFormat.expiry(SubscriptionMeta(expireEpochSec = in3), now))
    }

    @Test
    fun byteFormatting() {
        assertEquals("512 B", HomeFormat.bytes(512, Locale.US))
        assertEquals("1.5 KB", HomeFormat.bytes(1536, Locale.US))
        assertEquals("20 GB", HomeFormat.bytes(20L * 1024 * 1024 * 1024, Locale.US))
    }
}
