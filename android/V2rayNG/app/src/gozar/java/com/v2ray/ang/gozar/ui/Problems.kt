package com.v2ray.ang.gozar.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import com.v2ray.ang.R

/** What the customer can do about a problem. */
enum class Fix { RENEW, REFRESH, OTHER_SERVER, RETRY, SUPPORT, HELPER }

/** A problem explained in plain words, with the actions that can solve it (most useful first). */
enum class Problem(val icon: Int, val title: Int, val body: Int, val fixes: List<Fix>) {
    EXPIRED(R.drawable.gz_ic_timer, R.string.gz_p_expired, R.string.gz_p_expired_body, listOf(Fix.RENEW, Fix.REFRESH)),
    QUOTA_USED(R.drawable.gz_ic_data, R.string.gz_p_quota, R.string.gz_p_quota_body, listOf(Fix.RENEW, Fix.REFRESH)),
    NO_NETWORK(R.drawable.gz_ic_wifi_off, R.string.gz_p_offline, R.string.gz_p_offline_body, listOf(Fix.RETRY)),
    NO_SERVERS(R.drawable.gz_ic_refresh, R.string.gz_p_no_servers, R.string.gz_p_no_servers_body, listOf(Fix.REFRESH, Fix.SUPPORT)),
    SERVERS_DOWN(R.drawable.gz_ic_swap, R.string.gz_p_servers_down, R.string.gz_p_servers_down_body, listOf(Fix.OTHER_SERVER, Fix.REFRESH, Fix.SUPPORT, Fix.HELPER)),
    PERMISSION(R.drawable.gz_ic_lock_open, R.string.gz_p_permission, R.string.gz_p_permission_body, listOf(Fix.RETRY)),
    START_FAILED(R.drawable.gz_ic_warning, R.string.gz_p_start_failed, R.string.gz_p_start_failed_body, listOf(Fix.RETRY, Fix.OTHER_SERVER, Fix.SUPPORT)),
}

object Diagnose {
    /**
     * Picks the one problem to show. Account problems come first (renewing is the real fix even
     * when the tunnel also fails), then the device's own network, then server-side failures.
     */
    fun problem(state: HomeUiState, deviceOnline: Boolean, nowMs: Long): Problem? {
        val card = state.primary ?: return null
        val failed = state.conn is ConnState.Error || state.conn is ConnState.NoInternet || state.lastFailure != null
        val expiry = HomeFormat.expiry(card.meta, nowMs)
        val usage = HomeFormat.usage(card.meta)
        if (expiry is Expiry.Expired) return Problem.EXPIRED
        if (usage is Usage.Capped && usage.usedBytes >= usage.totalBytes) return Problem.QUOTA_USED
        if (card.servers.isEmpty()) return Problem.NO_SERVERS
        if (!failed) return null
        if (!deviceOnline) return Problem.NO_NETWORK
        return when (state.lastFailure) {
            Failure.PERMISSION -> Problem.PERMISSION
            Failure.NO_WORKING_SERVER -> Problem.SERVERS_DOWN
            Failure.START -> Problem.START_FAILED
            null -> if (state.conn is ConnState.NoInternet) Problem.SERVERS_DOWN else Problem.START_FAILED
        }
    }
}

/** Why the last connect attempt failed (set by the ViewModel, cleared on the next attempt). */
enum class Failure { PERMISSION, NO_WORKING_SERVER, START }

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun ProblemCard(problem: Problem, onFix: (Fix) -> Unit) {
    val scheme = MaterialTheme.colorScheme
    val tint = if (problem == Problem.EXPIRED || problem == Problem.QUOTA_USED) scheme.tertiary else scheme.error
    Card(
        shape = RoundedCornerShape(16.dp),
        colors = CardDefaults.cardColors(containerColor = scheme.surfaceContainerLow),
        modifier = Modifier.fillMaxWidth(),
    ) {
        Column(Modifier.padding(16.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                IconBadge(problem.icon, tint)
                Spacer(Modifier.width(12.dp))
                Text(stringResource(problem.title), style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold, modifier = Modifier.weight(1f))
            }
            Spacer(Modifier.height(8.dp))
            Text(stringResource(problem.body), style = MaterialTheme.typography.bodyMedium, color = scheme.onSurfaceVariant)
            Spacer(Modifier.height(12.dp))
            FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                problem.fixes.forEachIndexed { i, fix ->
                    val label = stringResource(
                        when (fix) {
                            Fix.RENEW -> R.string.gz_fix_renew
                            Fix.REFRESH -> R.string.gz_fix_refresh
                            Fix.OTHER_SERVER -> R.string.gz_fix_other_server
                            Fix.RETRY -> R.string.gz_fix_retry
                            Fix.SUPPORT -> R.string.gz_fix_support
                            Fix.HELPER -> R.string.gz_fix_helper
                        }
                    )
                    if (i == 0) Button(onClick = { onFix(fix) }) { Text(label) }
                    else OutlinedButton(onClick = { onFix(fix) }) { Text(label) }
                }
            }
        }
    }
}
