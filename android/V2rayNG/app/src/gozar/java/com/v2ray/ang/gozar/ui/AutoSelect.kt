package com.v2ray.ang.gozar.ui

/**
 * Automatic server choice. Candidates are ranked by the core's real delay test
 * (a full request through each server), not by TCP ping alone, so a server that
 * accepts connections but does not pass traffic is never chosen.
 */
object AutoSelect {
    /** How often a running tunnel is re-evaluated while the app is open. */
    const val CHECK_INTERVAL_MS = 5 * 60 * 1000L

    /** Minimum time between two quality-based switches (failures switch immediately). */
    const val MIN_SWITCH_INTERVAL_MS = 10 * 60 * 1000L

    /** A candidate must be this much faster, relatively and absolutely, to justify a switch. */
    const val REL_IMPROVEMENT = 0.7
    const val ABS_IMPROVEMENT_MS = 150L

    /** Lowest positive delay; ties keep the earlier (subscription) order. Null when nothing works. */
    fun best(results: Map<String, Long>, order: List<String>): String? =
        order.filter { (results[it] ?: -1) > 0 }.minByOrNull { results.getValue(it) }

    /**
     * Whether to move from [current] to [candidate].
     * @param currentDelay delay measured through the running tunnel; <= 0 or null means it failed.
     */
    fun shouldSwitch(
        current: String?,
        currentDelay: Long?,
        candidate: String?,
        candidateDelay: Long?,
        lastSwitchAtMs: Long,
        nowMs: Long,
    ): Boolean {
        if (candidate == null || candidateDelay == null || candidateDelay <= 0) return false
        if (candidate == current) return false
        val currentFailed = currentDelay == null || currentDelay <= 0
        if (currentFailed) return true
        if (nowMs - lastSwitchAtMs < MIN_SWITCH_INTERVAL_MS) return false
        return candidateDelay <= currentDelay!! * REL_IMPROVEMENT && currentDelay - candidateDelay >= ABS_IMPROVEMENT_MS
    }
}
