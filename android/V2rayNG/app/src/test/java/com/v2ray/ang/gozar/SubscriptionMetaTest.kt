package com.v2ray.ang.gozar

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class SubscriptionMetaTest {
    @Test
    fun parsesFullUserInfo() {
        val m = SubscriptionMeta.fromHeaders(
            mapOf(
                "subscription-userinfo" to "upload=100; download=200; total=1073741824; expire=1790000000",
                "profile-title" to "gozar test",
                "profile-update-interval" to "12",
            ), 5L
        )
        assertEquals(100L, m.uploadBytes)
        assertEquals(300L, m.usedBytes)
        assertEquals(1073741824L, m.totalBytes)
        assertEquals(1790000000L, m.expireEpochSec)
        assertEquals("gozar test", m.title)
        assertEquals(12, m.updateIntervalHours)
        assertEquals(5L, m.fetchedAtMs)
    }

    @Test
    fun missingHeadersStayUnknown() {
        val m = SubscriptionMeta.fromHeaders(emptyMap(), 1L)
        assertNull(m.usedBytes)
        assertNull(m.totalBytes)
        assertNull(m.expireEpochSec)
        assertNull(m.title)
        assertNull(m.updateIntervalHours)
    }

    @Test
    fun zeroTotalIsKeptAsDeclaredAndZeroExpireIsUnknown() {
        val m = SubscriptionMeta.fromHeaders(mapOf("subscription-userinfo" to "upload=0;download=0;total=0;expire=0"), 1L)
        assertEquals(0L, m.totalBytes)
        assertEquals(0L, m.usedBytes)
        assertNull(m.expireEpochSec)
    }

    @Test
    fun toleratesDecimalsSpacingAndGarbage() {
        val info = SubscriptionMeta.parseUserInfo(" Upload = 1.5e3 ;download=abc; total=-5; bogus ; expire=10")
        assertEquals(1500L, info["upload"])
        assertNull(info["download"])
        assertNull(info["total"])
        assertEquals(10L, info["expire"])
    }

    @Test
    fun intervalIsClamped() {
        assertEquals(SubscriptionMeta.MIN_INTERVAL_H, SubscriptionMeta.fromHeaders(mapOf("profile-update-interval" to "0.01"), 0).updateIntervalHours)
        assertEquals(SubscriptionMeta.MAX_INTERVAL_H, SubscriptionMeta.fromHeaders(mapOf("profile-update-interval" to "100000"), 0).updateIntervalHours)
        assertNull(SubscriptionMeta.fromHeaders(mapOf("profile-update-interval" to "-3"), 0).updateIntervalHours)
    }

    @Test
    fun plainTitleIsSanitized() {
        assertEquals("abc", SubscriptionMeta.parseTitle("  a\u0000b\nc  "))
        assertNull(SubscriptionMeta.parseTitle("   "))
    }
}
