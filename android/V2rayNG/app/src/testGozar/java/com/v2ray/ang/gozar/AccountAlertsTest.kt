package com.v2ray.ang.gozar

import com.v2ray.ang.gozar.AccountAlerts.Kind
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class AccountAlertsTest {
    private val now = 1_800_000_000_000L
    private val day = 24L * 60 * 60 * 1000

    private fun expiring(inMs: Long) = SubscriptionMeta(expireEpochSec = (now + inMs) / 1000)

    @Test
    fun noAlertWithoutFiguresOrWhenFar() {
        assertNull(AccountAlerts.due(null, now, emptySet()))
        assertNull(AccountAlerts.due(SubscriptionMeta(), now, emptySet()))
        assertNull(AccountAlerts.due(expiring(10 * day), now, emptySet()))
        assertNull(AccountAlerts.due(SubscriptionMeta(uploadBytes = 0, downloadBytes = 50, totalBytes = 100), now, emptySet()))
    }

    @Test
    fun expiringSoonRoundsDaysUp() {
        val a = AccountAlerts.due(expiring(2 * day + 1000), now, emptySet())!!
        assertEquals(Kind.EXPIRES_SOON, a.kind)
        assertEquals(3L, a.daysLeft)
    }

    @Test
    fun expiredAndQuota() {
        assertEquals(Kind.EXPIRED, AccountAlerts.due(expiring(-1000), now, emptySet())!!.kind)
        val low = AccountAlerts.due(SubscriptionMeta(uploadBytes = 0, downloadBytes = 92, totalBytes = 100), now, emptySet())!!
        assertEquals(Kind.QUOTA_LOW, low.kind)
        assertEquals(92, low.percentUsed)
        assertEquals(Kind.QUOTA_USED, AccountAlerts.due(SubscriptionMeta(uploadBytes = 60, downloadBytes = 50, totalBytes = 100), now, emptySet())!!.kind)
    }

    @Test
    fun eachEventOnlyOnceButRenewalFiresAgain() {
        val meta = expiring(day)
        val first = AccountAlerts.due(meta, now, emptySet())!!
        assertNull(AccountAlerts.due(meta, now, setOf(first.key)))
        // After renewing, the expiry date changes, so the next reminder is a new event.
        val renewed = expiring(day + 1000)
        assertEquals(Kind.EXPIRES_SOON, AccountAlerts.due(renewed, now, setOf(first.key))!!.kind)
    }

    @Test
    fun secondAlertAfterFirstWasSent() {
        val meta = SubscriptionMeta(expireEpochSec = (now + day) / 1000, uploadBytes = 0, downloadBytes = 95, totalBytes = 100)
        val first = AccountAlerts.due(meta, now, emptySet())!!
        assertEquals(Kind.EXPIRES_SOON, first.kind)
        assertEquals(Kind.QUOTA_LOW, AccountAlerts.due(meta, now, setOf(first.key))!!.kind)
    }
}
