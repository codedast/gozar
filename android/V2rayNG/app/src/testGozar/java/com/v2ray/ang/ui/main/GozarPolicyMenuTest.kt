package com.v2ray.ang.ui.main

import com.v2ray.ang.gozar.GozarPolicy
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Test

class GozarPolicyMenuTest {
    @Test
    fun exportIsDisabledInGozar() {
        assertFalse(GozarPolicy.configExportAllowed)
        assertFalse(GozarPolicy.subscriptionServerEditAllowed)
        assertFalse(GozarPolicy.upstreamLinksAllowed)
    }

    @Test
    fun serverMenusContainNoShareActions() {
        assertEquals(emptyList<ServerMenuAction>(), serverMenuActions(isComplexProfile = false, includeManagementActions = false))
        assertEquals(listOf(ServerMenuAction.Edit, ServerMenuAction.Delete), serverMenuActions(isComplexProfile = false, includeManagementActions = true))
        assertEquals(listOf(ServerMenuAction.Edit, ServerMenuAction.Delete), serverMenuActions(isComplexProfile = true, includeManagementActions = true))
    }
}
