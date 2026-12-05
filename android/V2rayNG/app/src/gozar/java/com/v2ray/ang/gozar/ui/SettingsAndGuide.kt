package com.v2ray.ang.gozar.ui

import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.FilterChip
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.rememberModalBottomSheetState
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.ColorFilter
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import com.v2ray.ang.R

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun SettingsSheet(
    state: HomeUiState,
    actions: HomeActions,
    onGuide: () -> Unit,
    onBypass: () -> Unit,
    onAdvanced: () -> Unit,
    onDismiss: () -> Unit,
) {
    ModalBottomSheet(onDismissRequest = onDismiss, sheetState = rememberModalBottomSheetState(skipPartiallyExpanded = true)) {
        Column(
            Modifier
                .navigationBarsPadding()
                .verticalScroll(rememberScrollState())
                .padding(start = 20.dp, end = 20.dp, bottom = 16.dp),
        ) {
            Text(stringResource(R.string.gz_settings), style = MaterialTheme.typography.titleLarge)
            Spacer(Modifier.height(16.dp))

            Text(stringResource(R.string.gz_theme), style = MaterialTheme.typography.titleSmall, color = MaterialTheme.colorScheme.primary)
            Column(Modifier.selectableGroup()) {
                listOf(
                    ThemeMode.SYSTEM to R.string.gz_theme_system,
                    ThemeMode.LIGHT to R.string.gz_theme_light,
                    ThemeMode.DARK to R.string.gz_theme_dark,
                ).forEach { (mode, label) ->
                    Row(
                        verticalAlignment = Alignment.CenterVertically,
                        modifier = Modifier
                            .fillMaxWidth()
                            .selectable(selected = state.themeMode == mode, role = Role.RadioButton) { actions.setTheme(mode) }
                            .padding(vertical = 4.dp),
                    ) {
                        RadioButton(selected = state.themeMode == mode, onClick = null)
                        Spacer(Modifier.width(8.dp))
                        Text(stringResource(label), style = MaterialTheme.typography.bodyLarge)
                    }
                }
            }

            HorizontalDivider(Modifier.padding(vertical = 12.dp))
            Text(stringResource(R.string.gz_language), style = MaterialTheme.typography.titleSmall, color = MaterialTheme.colorScheme.primary)
            val isFa = LocalConfiguration.current.locales[0].language == "fa"
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.padding(top = 8.dp)) {
                // Language names are shown in their own language on purpose.
                FilterChip(selected = isFa, onClick = { if (!isFa) actions.setLanguage("fa") }, label = { Text("فارسی") })
                FilterChip(selected = !isFa, onClick = { if (isFa) actions.setLanguage("en") }, label = { Text("English") })
            }

            HorizontalDivider(Modifier.padding(vertical = 12.dp))
            Row(
                verticalAlignment = Alignment.CenterVertically,
                modifier = Modifier
                    .fillMaxWidth()
                    .toggleable(value = state.iranDirect, role = Role.Switch) { actions.setIranDirect(it) },
            ) {
                Column(Modifier.weight(1f)) {
                    Text(stringResource(R.string.gz_iran_direct), style = MaterialTheme.typography.bodyLarge)
                    Text(stringResource(R.string.gz_iran_direct_desc), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Spacer(Modifier.width(12.dp))
                Switch(checked = state.iranDirect, onCheckedChange = null)
            }

            HorizontalDivider(Modifier.padding(vertical = 12.dp))
            Row(
                verticalAlignment = Alignment.CenterVertically,
                modifier = Modifier
                    .fillMaxWidth()
                    .toggleable(value = state.autoSelect, role = Role.Switch) { actions.setAutoSelect(it) },
            ) {
                Column(Modifier.weight(1f)) {
                    Text(stringResource(R.string.gz_auto_select_setting), style = MaterialTheme.typography.bodyLarge)
                    Text(stringResource(R.string.gz_auto_desc), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    Text(stringResource(R.string.gz_auto_note), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Spacer(Modifier.width(12.dp))
                Switch(checked = state.autoSelect, onCheckedChange = null)
            }

            HorizontalDivider(Modifier.padding(vertical = 12.dp))
            Row(
                verticalAlignment = Alignment.CenterVertically,
                modifier = Modifier
                    .fillMaxWidth()
                    .toggleable(value = state.startOnBoot, role = Role.Switch) { actions.setStartOnBoot(it) },
            ) {
                IconBadge(R.drawable.gz_ic_power, MaterialTheme.colorScheme.primary, 40.dp)
                Spacer(Modifier.width(12.dp))
                Column(Modifier.weight(1f)) {
                    Text(stringResource(R.string.gz_boot), style = MaterialTheme.typography.bodyLarge)
                    Text(stringResource(R.string.gz_boot_desc), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Spacer(Modifier.width(12.dp))
                Switch(checked = state.startOnBoot, onCheckedChange = null)
            }
            Spacer(Modifier.height(8.dp))
            var showKill by rememberSaveable { mutableStateOf(false) }
            BadgeRow(
                R.drawable.gz_ic_shield, MaterialTheme.colorScheme.primary,
                stringResource(R.string.gz_kill_title), stringResource(R.string.gz_kill_short),
                onClick = { showKill = true },
            )
            if (showKill) KillSwitchDialog(onOpenSettings = actions::openAlwaysOnSettings, onClose = { showKill = false })
            Spacer(Modifier.height(8.dp))
            BadgeRow(
                R.drawable.gz_ic_apps, MaterialTheme.colorScheme.tertiary,
                stringResource(R.string.gz_bypass_title),
                if (state.bypassAppCount > 0) stringResource(R.string.gz_bypass_count, state.bypassAppCount) else stringResource(R.string.gz_bypass_none),
                onClick = onBypass,
            )

            HorizontalDivider(Modifier.padding(vertical = 12.dp))
            var confirmTechnical by rememberSaveable { mutableStateOf(false) }
            Row(
                verticalAlignment = Alignment.CenterVertically,
                modifier = Modifier
                    .fillMaxWidth()
                    .toggleable(value = state.technicalMode, role = Role.Switch) {
                        if (it) confirmTechnical = true else actions.setTechnicalMode(false)
                    },
            ) {
                Column(Modifier.weight(1f)) {
                    Text(stringResource(R.string.gz_technical_mode), style = MaterialTheme.typography.bodyLarge)
                    Text(stringResource(R.string.gz_technical_desc), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Spacer(Modifier.width(12.dp))
                Switch(checked = state.technicalMode, onCheckedChange = null)
            }
            if (confirmTechnical) {
                AlertDialog(
                    onDismissRequest = { confirmTechnical = false },
                    title = { Text(stringResource(R.string.gz_technical_mode)) },
                    text = { Text(stringResource(R.string.gz_technical_warning)) },
                    confirmButton = {
                        TextButton(onClick = { confirmTechnical = false; actions.setTechnicalMode(true) }) {
                            Text(stringResource(R.string.gz_technical_enable))
                        }
                    },
                    dismissButton = { TextButton(onClick = { confirmTechnical = false }) { Text(stringResource(R.string.gz_add_cancel)) } },
                )
            }

            HorizontalDivider(Modifier.padding(vertical = 12.dp))
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                FilledTonalButton(onClick = onGuide, modifier = Modifier.fillMaxWidth()) { Text(stringResource(R.string.gz_guide)) }
                OutlinedButton(onClick = onAdvanced, modifier = Modifier.fillMaxWidth()) { Text(stringResource(R.string.gz_advanced)) }
            }
            // Some OEM gesture/3-button bars report no inset inside the sheet window; keep the last button clear.
            Spacer(Modifier.height(48.dp))
        }
    }
}

private data class GuideStep(val title: Int, val body: Int, val buy: Boolean = false)

private val guideSteps = listOf(
    GuideStep(R.string.gz_guide1_title, R.string.gz_guide1_body, buy = true),
    GuideStep(R.string.gz_guide2_title, R.string.gz_guide2_body),
    GuideStep(R.string.gz_guide3_title, R.string.gz_guide3_body),
    GuideStep(R.string.gz_guide4_title, R.string.gz_guide4_body),
    GuideStep(R.string.gz_guide5_title, R.string.gz_guide5_body),
)

/** First-run and on-demand guide: buying, adding a subscription, connecting, everyday use. */
@Composable
fun GuideDialog(onBuy: () -> Unit, onClose: () -> Unit) {
    var index by rememberSaveable { mutableIntStateOf(0) }
    val step = guideSteps[index]
    val last = index == guideSteps.lastIndex
    Dialog(onDismissRequest = onClose, properties = DialogProperties(usePlatformDefaultWidth = false)) {
        Surface(color = MaterialTheme.colorScheme.background, modifier = Modifier.fillMaxSize()) {
            Column(
                Modifier
                    .safeDrawingPadding()
                    .padding(24.dp),
            ) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Text(
                        stringResource(R.string.gz_guide_step, index + 1, guideSteps.size),
                        style = MaterialTheme.typography.labelLarge,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                        modifier = Modifier.weight(1f),
                    )
                    if (!last) TextButton(onClick = onClose) { Text(stringResource(R.string.gz_guide_skip)) }
                }
                LinearProgressIndicator(
                    progress = { (index + 1f) / guideSteps.size },
                    modifier = Modifier.fillMaxWidth().padding(vertical = 8.dp),
                )
                Column(
                    horizontalAlignment = Alignment.CenterHorizontally,
                    modifier = Modifier
                        .weight(1f)
                        .fillMaxWidth()
                        .verticalScroll(rememberScrollState())
                        .padding(top = 24.dp),
                ) {
                    Image(
                        painterResource(R.drawable.gozar_mark),
                        contentDescription = null,
                        colorFilter = ColorFilter.tint(MaterialTheme.colorScheme.primary),
                        modifier = Modifier.size(72.dp),
                    )
                    Spacer(Modifier.height(24.dp))
                    Text(stringResource(step.title), style = MaterialTheme.typography.headlineSmall, fontWeight = FontWeight.Bold)
                    Spacer(Modifier.height(16.dp))
                    Text(
                        stringResource(step.body),
                        style = MaterialTheme.typography.bodyLarge,
                        modifier = Modifier.fillMaxWidth(),
                    )
                    if (step.buy) {
                        Spacer(Modifier.height(20.dp))
                        FilledTonalButton(onClick = onBuy) { Text(stringResource(R.string.gz_guide_buy_action)) }
                    }
                }
                Row(horizontalArrangement = Arrangement.spacedBy(12.dp), modifier = Modifier.fillMaxWidth()) {
                    if (index > 0) {
                        OutlinedButton(onClick = { index-- }, modifier = Modifier.weight(1f)) { Text(stringResource(R.string.gz_guide_prev)) }
                    }
                    Button(onClick = { if (last) onClose() else index++ }, modifier = Modifier.weight(1f)) {
                        Text(stringResource(if (last) R.string.gz_guide_done else R.string.gz_guide_next))
                    }
                }
            }
        }
    }
}

/** First run: one page, three short steps, then straight to the app. */
@Composable
fun WelcomeDialog(onBuy: () -> Unit, onClose: () -> Unit) {
    Dialog(onDismissRequest = onClose, properties = DialogProperties(usePlatformDefaultWidth = false)) {
        Surface(color = MaterialTheme.colorScheme.background, modifier = Modifier.fillMaxSize()) {
            Column(
                horizontalAlignment = Alignment.CenterHorizontally,
                modifier = Modifier.safeDrawingPadding().padding(24.dp),
            ) {
                Column(
                    horizontalAlignment = Alignment.CenterHorizontally,
                    modifier = Modifier.weight(1f).fillMaxWidth().verticalScroll(rememberScrollState()).padding(top = 32.dp),
                ) {
                    Image(
                        painterResource(R.drawable.gozar_mark),
                        contentDescription = null,
                        colorFilter = ColorFilter.tint(MaterialTheme.colorScheme.primary),
                        modifier = Modifier.size(88.dp),
                    )
                    Spacer(Modifier.height(20.dp))
                    Text(stringResource(R.string.gz_welcome_title), style = MaterialTheme.typography.headlineSmall, fontWeight = FontWeight.Bold)
                    Spacer(Modifier.height(24.dp))
                    WelcomeStep(R.drawable.gz_ic_bot, MaterialTheme.colorScheme.tertiary, R.string.gz_welcome_1)
                    WelcomeStep(R.drawable.gz_ic_paste, MaterialTheme.colorScheme.secondary, R.string.gz_welcome_2)
                    WelcomeStep(R.drawable.gz_ic_power, MaterialTheme.colorScheme.primary, R.string.gz_welcome_3)
                }
                OutlinedButton(onClick = onBuy, modifier = Modifier.fillMaxWidth()) { Text(stringResource(R.string.gz_guide_buy_action)) }
                Spacer(Modifier.height(8.dp))
                Button(onClick = onClose, modifier = Modifier.fillMaxWidth()) { Text(stringResource(R.string.gz_welcome_start)) }
            }
        }
    }
}

@Composable
private fun WelcomeStep(icon: Int, tint: androidx.compose.ui.graphics.Color, text: Int) {
    Row(verticalAlignment = Alignment.CenterVertically, modifier = Modifier.fillMaxWidth().padding(vertical = 8.dp)) {
        IconBadge(icon, tint)
        Spacer(Modifier.width(14.dp))
        Text(stringResource(text), style = MaterialTheme.typography.bodyLarge, modifier = Modifier.weight(1f))
    }
}
