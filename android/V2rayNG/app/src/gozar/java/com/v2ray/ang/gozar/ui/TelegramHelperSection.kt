package com.v2ray.ang.gozar.ui

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.selection.toggleable
import androidx.compose.material3.Button
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextDirection
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.unit.dp
import com.v2ray.ang.R

/** Telegram helper route controls, shown in the Support sheet. */
@Composable
fun TelegramHelperSection(actions: HomeActions) {
    var on by remember { mutableStateOf(actions.telegramHelperOn()) }
    Column {
        Text(stringResource(R.string.gz_tg_desc), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
        Row(
            verticalAlignment = Alignment.CenterVertically,
            modifier = Modifier
                .fillMaxWidth()
                .toggleable(value = on, role = Role.Switch) { on = it; actions.setTelegramHelper(it) }
                .padding(vertical = 6.dp),
        ) {
            Text(stringResource(R.string.gz_tg_enable), modifier = Modifier.weight(1f))
            Spacer(Modifier.width(8.dp))
            Switch(checked = on, onCheckedChange = null)
        }
        Button(onClick = actions::addTelegramProxy, enabled = on, modifier = Modifier.fillMaxWidth()) {
            Text(stringResource(R.string.gz_tg_add))
        }
        Text(stringResource(R.string.gz_tg_steps), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant, modifier = Modifier.padding(top = 6.dp))
        Text(stringResource(R.string.gz_tg_auto_note), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant, modifier = Modifier.padding(top = 2.dp))

        // Built-in Worker is always used; the user may add their own (e.g. if the built-in one is filtered).
        HorizontalDivider(Modifier.padding(vertical = 10.dp))
        Text(stringResource(R.string.gz_tg_worker_title), style = MaterialTheme.typography.bodyLarge)
        Text(
            stringResource(R.string.gz_tg_worker_builtin, com.v2ray.ang.gozar.tg.TgHelperPrefs.BUILT_IN_WORKER),
            style = MaterialTheme.typography.bodySmall,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
        )
        var worker by remember { mutableStateOf(actions.customWorker()) }
        val context = LocalContext.current
        OutlinedTextField(
            value = worker,
            onValueChange = { worker = it },
            placeholder = { Text(stringResource(R.string.gz_tg_worker_hint)) },
            singleLine = true,
            textStyle = MaterialTheme.typography.bodyLarge.copy(textDirection = TextDirection.Ltr),
            modifier = Modifier.fillMaxWidth().padding(top = 6.dp),
        )
        OutlinedButton(
            onClick = {
                val ok = actions.setCustomWorker(worker)
                android.widget.Toast.makeText(
                    context,
                    if (ok) R.string.gz_tg_worker_saved else R.string.gz_tg_worker_invalid,
                    android.widget.Toast.LENGTH_SHORT,
                ).show()
            },
            modifier = Modifier.fillMaxWidth().padding(top = 6.dp),
        ) { Text(stringResource(R.string.gz_tg_worker_save)) }
    }
}
