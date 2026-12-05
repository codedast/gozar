package com.v2ray.ang.gozar.ui

import com.v2ray.ang.gozar.SubscriptionMeta
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class DiagnoseTest {
    private val now = 1_800_000_000_000L
    private val server = ServerOption("g", "s", "d")

    private fun state(meta: SubscriptionMeta? = null, conn: ConnState = ConnState.Disconnected, failure: Failure? = null, servers: List<ServerOption> = listOf(server)) =
        HomeUiState(primary = SubscriptionCard("id", "t", 0, meta, servers), conn = conn, lastFailure = failure)

    @Test
    fun nothingWhenHealthyOrNoSubscription() {
        assertNull(Diagnose.problem(HomeUiState(), true, now))
        assertNull(Diagnose.problem(state(), true, now))
        assertNull(Diagnose.problem(state(conn = ConnState.Connected(100)), true, now))
    }

    @Test
    fun accountProblemsComeFirstEvenWithoutAFailure() {
        val expired = SubscriptionMeta(expireEpochSec = now / 1000 - 10)
        assertEquals(Problem.EXPIRED, Diagnose.problem(state(expired), true, now))
        val used = SubscriptionMeta(uploadBytes = 5, downloadBytes = 5, totalBytes = 10)
        assertEquals(Problem.QUOTA_USED, Diagnose.problem(state(used, conn = ConnState.NoInternet), false, now))
        assertEquals(Problem.NO_SERVERS, Diagnose.problem(state(servers = emptyList()), true, now))
    }

    @Test
    fun offlineBeatsServerFailures() {
        assertEquals(Problem.NO_NETWORK, Diagnose.problem(state(conn = ConnState.Error(null)), false, now))
        assertEquals(Problem.NO_NETWORK, Diagnose.problem(state(conn = ConnState.NoInternet), false, now))
    }

    @Test
    fun failureKindsMapToPlainProblems() {
        assertEquals(Problem.PERMISSION, Diagnose.problem(state(failure = Failure.PERMISSION), true, now))
        assertEquals(Problem.SERVERS_DOWN, Diagnose.problem(state(conn = ConnState.Error(null), failure = Failure.NO_WORKING_SERVER), true, now))
        assertEquals(Problem.START_FAILED, Diagnose.problem(state(conn = ConnState.Error("x"), failure = Failure.START), true, now))
        assertEquals(Problem.SERVERS_DOWN, Diagnose.problem(state(conn = ConnState.NoInternet), true, now))
    }
}
