package com.v2ray.ang.gozar.ui

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import com.v2ray.ang.R

/**
 * Android's own kill switch: "Always-on VPN" + "Block connections without VPN" for gozar. The system
 * then blocks every app's traffic whenever gozar's tunnel is down (reconnects, server switches,
 * crashes, after reboot), so the user's real IP is never used. Apps cannot switch it on themselves;
 * this explains the two taps and opens the right settings page.
 */
@Composable
fun KillSwitchDialog(onOpenSettings: () -> Unit, onClose: () -> Unit) {
    AlertDialog(
        onDismissRequest = onClose,
        icon = { IconBadge(R.drawable.gz_ic_shield, MaterialTheme.colorScheme.primary, 52.dp) },
        title = { Text(stringResource(R.string.gz_kill_title)) },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState())) {
                Text(stringResource(R.string.gz_kill_why), style = MaterialTheme.typography.bodyMedium)
                Spacer(Modifier.height(12.dp))
                listOf(R.string.gz_kill_step1, R.string.gz_kill_step2, R.string.gz_kill_step3).forEachIndexed { i, step ->
                    Row(verticalAlignment = Alignment.Top, modifier = Modifier.fillMaxWidth().padding(vertical = 4.dp)) {
                        Text("${i + 1}.", fontWeight = FontWeight.Bold)
                        Spacer(Modifier.width(8.dp))
                        Text(stringResource(step), style = MaterialTheme.typography.bodyMedium)
                    }
                }
                Spacer(Modifier.height(8.dp))
                Text(stringResource(R.string.gz_kill_note), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
        },
        confirmButton = { Button(onClick = { onOpenSettings(); onClose() }) { Text(stringResource(R.string.gz_kill_open)) } },
        dismissButton = { TextButton(onClick = onClose) { Text(stringResource(R.string.gz_add_cancel)) } },
    )
}
