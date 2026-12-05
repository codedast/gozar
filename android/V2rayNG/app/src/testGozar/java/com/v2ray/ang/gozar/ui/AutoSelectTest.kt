package com.v2ray.ang.gozar.ui

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class AutoSelectTest {
    private val order = listOf("a", "b", "c")
    private val now = 100_000_000L
    private val longAgo = now - AutoSelect.MIN_SWITCH_INTERVAL_MS - 1

    @Test
    fun bestIgnoresFailuresAndKeepsOrderOnTies() {
        assertEquals("b", AutoSelect.best(mapOf("a" to -1L, "b" to 300L, "c" to 400L), order))
        assertEquals("a", AutoSelect.best(mapOf("a" to 300L, "b" to 300L), order))
        assertNull(AutoSelect.best(mapOf("a" to -1L, "b" to 0L), order))
        assertNull(AutoSelect.best(emptyMap(), order))
    }

    @Test
    fun switchesImmediatelyWhenCurrentFails() {
        assertTrue(AutoSelect.shouldSwitch("a", -1, "b", 900, lastSwitchAtMs = now, nowMs = now))
        assertTrue(AutoSelect.shouldSwitch("a", null, "b", 900, lastSwitchAtMs = now, nowMs = now))
    }

    @Test
    fun switchesOnlyForClearImprovementAndNotTooOften() {
        assertTrue(AutoSelect.shouldSwitch("a", 1000, "b", 600, longAgo, now))
        assertFalse(AutoSelect.shouldSwitch("a", 1000, "b", 800, longAgo, now)) // < 30% better
        assertFalse(AutoSelect.shouldSwitch("a", 300, "b", 200, longAgo, now)) // < 150 ms better
        assertFalse(AutoSelect.shouldSwitch("a", 1000, "b", 600, now - 1000, now)) // too soon
    }

    @Test
    fun neverSwitchesToSameOrBrokenCandidate() {
        assertFalse(AutoSelect.shouldSwitch("a", -1, "a", 100, longAgo, now))
        assertFalse(AutoSelect.shouldSwitch("a", -1, "b", -1, longAgo, now))
        assertFalse(AutoSelect.shouldSwitch("a", -1, null, null, longAgo, now))
    }
}
