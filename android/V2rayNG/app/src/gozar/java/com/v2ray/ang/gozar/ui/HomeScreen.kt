package com.v2ray.ang.gozar.ui

import android.icu.text.DateFormat
import android.os.Build
import android.view.HapticFeedbackConstants
import android.icu.util.ULocale
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.animateColorAsState
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.spring
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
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
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Badge
import androidx.compose.material3.BadgedBox
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.rememberModalBottomSheetState
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.graphics.ColorFilter
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.core.os.ConfigurationCompat
import com.v2ray.ang.R
import java.util.Date
import java.util.Locale

/** Actions the screen asks the activity to perform (they need an Activity context). */
interface HomeActions {
    fun toggle()
    fun recheck()
    fun selectServer(guid: String)
    fun refresh()
    fun add(url: String, onDone: (Boolean) -> Unit)
    fun pasteFromClipboard(): String
    fun scanQr(onResult: (String?) -> Unit)
    fun openLink(link: TgLink)
    fun openAdvanced()
    fun setTheme(mode: ThemeMode)
    fun setAutoSelect(enabled: Boolean)
    fun guideClosed()
    fun setLanguage(code: String)
    fun setTechnicalMode(enabled: Boolean)
    fun setIranDirect(enabled: Boolean)
    fun openPost(url: String)
    fun setTelegramHelper(on: Boolean)
    fun addTelegramProxy()
    fun telegramHelperOn(): Boolean
    fun newsOpened()
    fun fix(fix: Fix)
    fun setStartOnBoot(enabled: Boolean)
    fun openAlwaysOnSettings()
    fun bypassSaved(count: Int)
    fun helperSheetClosed()
    fun setCustomWorker(address: String): Boolean
    fun customWorker(): String
}

@Composable
fun HomeScreen(state: HomeUiState, actions: HomeActions, showGuideInitially: Boolean, openNews: Boolean = false) {
    var showNews by rememberSaveable { mutableStateOf(false) }
    LaunchedEffect(openNews) { if (openNews) showNews = true }
    var showServers by rememberSaveable { mutableStateOf(false) }
    var showSettings by rememberSaveable { mutableStateOf(false) }
    var showGuide by rememberSaveable { mutableStateOf(false) }
    LaunchedEffect(showGuideInitially) { if (showGuideInitially) showGuide = true }
    var showSupport by rememberSaveable { mutableStateOf(false) }
    var showHelper by rememberSaveable { mutableStateOf(false) }
    var showBypass by rememberSaveable { mutableStateOf(false) }
    var showAdd by rememberSaveable { mutableStateOf(false) }
    val locale = currentLocale()

    Surface(color = MaterialTheme.colorScheme.background, modifier = Modifier.fillMaxSize()) {
        Column(
            modifier = Modifier
                .fillMaxSize()
                .safeDrawingPadding()
                .verticalScroll(rememberScrollState())
                .padding(horizontal = 20.dp, vertical = 12.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            TopBar(
                unread = state.newsUnread,
                helperOn = state.telegramHelperOn,
                onNews = { showNews = true; actions.newsOpened() },
                onHelper = { showHelper = true },
                onSupport = { showSupport = true },
                onSettings = { showSettings = true },
            )
            Spacer(Modifier.height(20.dp))

            val primary = state.primary
            if (state.loaded && primary == null) {
                EmptyState(
                    adding = state.adding,
                    onPaste = { actions.add(actions.pasteFromClipboard()) { } },
                    onScan = { actions.scanQr { r -> if (!r.isNullOrBlank()) actions.add(r) { } } },
                    onManual = { showAdd = true },
                    onBuy = { actions.openLink(TgLink.BOT) },
                )
                return@Column
            }

            ConnectButton(state.conn, enabled = state.selectedGuid != null, onClick = actions::toggle)
            Spacer(Modifier.height(16.dp))
            StatusLine(state.conn, state.rawPingMs, onRecheck = actions::recheck)
            val problem = Diagnose.problem(state, state.deviceOnline, System.currentTimeMillis())
            if (problem != null) {
                Spacer(Modifier.height(12.dp))
                ProblemCard(problem) { fix ->
                    when (fix) {
                        Fix.OTHER_SERVER -> showServers = true
                        Fix.SUPPORT -> showSupport = true
                        Fix.HELPER -> showHelper = true
                        else -> actions.fix(fix)
                    }
                }
            }
            Spacer(Modifier.height(24.dp))

            ServerRow(state.selectedName, state.autoSelect, onClick = { showServers = true })
            Spacer(Modifier.height(12.dp))
            if (primary != null) {
                SubscriptionCardView(primary, state.refreshing, locale, onRefresh = actions::refresh)
            }
            if (state.otherSubscriptionCount > 0) {
                Text(
                    stringResource(R.string.gz_sub_more, state.otherSubscriptionCount),
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                    modifier = Modifier.padding(top = 8.dp),
                )
            }
            Spacer(Modifier.height(12.dp))
            Row(horizontalArrangement = Arrangement.spacedBy(12.dp), modifier = Modifier.fillMaxWidth()) {
                Button(onClick = { actions.openLink(TgLink.BOT) }, modifier = Modifier.weight(1f)) {
                    Text(stringResource(R.string.gz_buy))
                }
                OutlinedButton(onClick = { showAdd = true }, modifier = Modifier.weight(1f)) {
                    Icon(painterResource(R.drawable.ic_add_24dp), contentDescription = null, modifier = Modifier.size(18.dp))
                    Spacer(Modifier.width(6.dp))
                    Text(stringResource(R.string.gz_add_title), textAlign = TextAlign.Center)
                }
            }
        }
    }

    if (showServers) {
        ServerSheet(
            state,
            onPick = { actions.selectServer(it); showServers = false },
            onAuto = { actions.setAutoSelect(true); showServers = false },
            onDismiss = { showServers = false },
        )
    }
    if (showNews) {
        NewsSheet(state.news, state.newsSyncedMs, onOpen = { actions.openPost(it.url) }, onDismiss = { showNews = false })
    }
    if (showSettings) {
        SettingsSheet(
            state,
            actions,
            onGuide = { showSettings = false; showGuide = true },
            onBypass = { showSettings = false; showBypass = true },
            onAdvanced = { showSettings = false; actions.openAdvanced() },
            onDismiss = { showSettings = false },
        )
    }
    if (showGuide) {
        // First run: one short welcome page. The full step-by-step guide stays in Settings.
        if (showGuideInitially) WelcomeDialog(onBuy = { actions.openLink(TgLink.BOT) }, onClose = { showGuide = false; actions.guideClosed() })
        else GuideDialog(onBuy = { actions.openLink(TgLink.BOT) }, onClose = { showGuide = false; actions.guideClosed() })
    }
    if (showSupport) {
        SupportSheet(onOpen = { actions.openLink(it); showSupport = false }, onDismiss = { showSupport = false })
    }
    if (showHelper) {
        TelegramHelperSheet(actions, onDismiss = { showHelper = false; actions.helperSheetClosed() })
    }
    if (showBypass) {
        BypassAppsDialog(onSaved = { showBypass = false; actions.bypassSaved(it) }, onClose = { showBypass = false })
    }
    if (showAdd) {
        AddDialog(state.adding, actions, onDismiss = { showAdd = false })
    }
}

@Composable
private fun currentLocale(): Locale =
    ConfigurationCompat.getLocales(LocalConfiguration.current).get(0) ?: Locale.getDefault()

@Composable
private fun TopBar(unread: Int, helperOn: Boolean, onNews: () -> Unit, onHelper: () -> Unit, onSupport: () -> Unit, onSettings: () -> Unit) {
    Row(verticalAlignment = Alignment.CenterVertically, modifier = Modifier.fillMaxWidth()) {
        Image(
            painterResource(R.drawable.gozar_logo_en),
            contentDescription = stringResource(R.string.gz_brand_line),
            colorFilter = ColorFilter.tint(MaterialTheme.colorScheme.primary),
            modifier = Modifier.height(40.dp),
        )
        Spacer(Modifier.weight(1f))
        BadgedBox(badge = { if (unread > 0) Badge { Text(unread.toString()) } }) {
            IconButton(onClick = onNews) {
                Icon(painterResource(R.drawable.ic_feedback_24dp), contentDescription = stringResource(R.string.gz_news_title))
            }
        }
        // Owner decision: the Telegram helper route has its own button, next to messages. A dot shows it is on.
        BadgedBox(badge = { if (helperOn) Badge(containerColor = MaterialTheme.colorScheme.primary) }) {
            IconButton(onClick = onHelper) {
                Icon(painterResource(R.drawable.gz_ic_shield), contentDescription = stringResource(R.string.gz_tg_title))
            }
        }
        IconButton(onClick = onSupport) {
            Icon(painterResource(R.drawable.ic_telegram_24dp), contentDescription = stringResource(R.string.gz_support))
        }
        IconButton(onClick = onSettings) {
            Icon(painterResource(R.drawable.ic_settings_24dp), contentDescription = stringResource(R.string.gz_settings))
        }
    }
}

@Composable
private fun ConnectButton(conn: ConnState, enabled: Boolean, onClick: () -> Unit) {
    val scheme = MaterialTheme.colorScheme
    val view = LocalView.current
    // A short confirm vibration when the connection is really up, a light reject when it fails.
    var lastConnected by remember { mutableStateOf(conn is ConnState.Connected) }
    LaunchedEffect(conn) {
        val now = conn is ConnState.Connected
        if (now && !lastConnected) {
            view.performHapticFeedback(if (Build.VERSION.SDK_INT >= 30) HapticFeedbackConstants.CONFIRM else HapticFeedbackConstants.LONG_PRESS)
        }
        if (conn is ConnState.Error && Build.VERSION.SDK_INT >= 30) view.performHapticFeedback(HapticFeedbackConstants.REJECT)
        lastConnected = now
    }
    // Gentle "breathing" while connecting, a springy pop when connected.
    val pulse = rememberInfiniteTransition(label = "pulse")
    val breathe by pulse.animateFloat(1f, 1.06f, infiniteRepeatable(tween(900), RepeatMode.Reverse), label = "breathe")
    val pop by animateFloatAsState(if (conn is ConnState.Connected) 1f else 0.94f, spring(dampingRatio = 0.45f, stiffness = 300f), label = "pop")
    val busy = conn is ConnState.Selecting || conn is ConnState.Connecting || conn is ConnState.Disconnecting || conn is ConnState.Verifying
    val on = conn is ConnState.Connected
    val warn = conn is ConnState.NoInternet || conn is ConnState.Error
    val fill by animateColorAsState(
        when {
            on -> scheme.primary
            warn -> scheme.tertiary
            else -> scheme.surfaceContainerLowest
        }, tween(300), label = "fill"
    )
    val markColor = if (on || warn) scheme.onPrimary else scheme.primary
    val running = conn is ConnState.Connected || conn is ConnState.Verifying || conn is ConnState.NoInternet
    val label = stringResource(if (running) R.string.gz_action_disconnect else R.string.gz_action_connect)
    val busyNow = conn is ConnState.Selecting || conn is ConnState.Connecting || conn is ConnState.Verifying
    Box(
        contentAlignment = Alignment.Center,
        modifier = Modifier
            .size(188.dp)
            .graphicsLayer {
                val k = if (busyNow) breathe else pop
                scaleX = k
                scaleY = k
            }
            .clip(CircleShape)
            .background(fill)
            .border(2.dp, if (on) scheme.primary else scheme.outlineVariant, CircleShape)
            .clickable(enabled = enabled && conn !is ConnState.Disconnecting && conn !is ConnState.Selecting, role = Role.Button) {
                view.performHapticFeedback(HapticFeedbackConstants.KEYBOARD_TAP)
                onClick()
            }
            .semantics { contentDescription = label },
    ) {
        Image(
            painterResource(R.drawable.gozar_mark),
            contentDescription = null,
            colorFilter = ColorFilter.tint(if (enabled) markColor else scheme.outline),
            modifier = Modifier.size(92.dp),
        )
        if (busy) CircularProgressIndicator(modifier = Modifier.size(188.dp), strokeWidth = 3.dp, color = scheme.primary)
    }
}

@Composable
private fun StatusLine(conn: ConnState, rawPingMs: Long?, onRecheck: () -> Unit) {
    val scheme = MaterialTheme.colorScheme
    val (text, color) = when (conn) {
        ConnState.Disconnected -> stringResource(R.string.gz_status_disconnected) to scheme.onSurfaceVariant
        ConnState.Selecting -> stringResource(R.string.gz_status_selecting) to scheme.onSurface
        ConnState.Connecting -> stringResource(R.string.gz_status_connecting) to scheme.onSurface
        ConnState.Verifying -> stringResource(R.string.gz_status_verifying) to scheme.onSurface
        is ConnState.Connected -> stringResource(R.string.gz_status_connected) to scheme.primary
        ConnState.NoInternet -> stringResource(R.string.gz_status_no_internet) to scheme.tertiary
        ConnState.Disconnecting -> stringResource(R.string.gz_status_disconnecting) to scheme.onSurface
        is ConnState.Error -> stringResource(R.string.gz_status_error) to scheme.error
    }
    Column(horizontalAlignment = Alignment.CenterHorizontally, modifier = Modifier.semantics { stateDescription = text }) {
        Text(text, color = color, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Medium, textAlign = TextAlign.Center)
        if (conn is ConnState.Connected || conn is ConnState.NoInternet) {
            Spacer(Modifier.height(4.dp))
            val real = if (conn is ConnState.Connected) stringResource(R.string.gz_real_delay, conn.delayMillis.toInt()) else null
            val raw = rawPingMs?.let { stringResource(R.string.gz_raw_ping, it.toInt()) } ?: stringResource(R.string.gz_raw_ping_unknown)
            Text(
                listOfNotNull(real, raw).joinToString("  ·  "),
                style = MaterialTheme.typography.bodyMedium,
                color = scheme.onSurfaceVariant,
                textAlign = TextAlign.Center,
            )
            TextButton(onClick = onRecheck) { Text(stringResource(R.string.gz_action_recheck)) }
        }
    }
}

@Composable
private fun ServerRow(name: String?, auto: Boolean, onClick: () -> Unit) {
    Card(
        onClick = onClick,
        shape = RoundedCornerShape(16.dp),
        colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surfaceContainerLowest),
        modifier = Modifier.fillMaxWidth(),
    ) {
        Row(verticalAlignment = Alignment.CenterVertically, modifier = Modifier.padding(16.dp)) {
            Column(Modifier.weight(1f)) {
                Text(stringResource(R.string.gz_server), style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                val shown = name ?: stringResource(R.string.gz_server_none)
                Text(
                    if (auto) stringResource(R.string.gz_auto_current, shown) else shown,
                    style = MaterialTheme.typography.bodyLarge,
                    maxLines = 2,
                    overflow = TextOverflow.Ellipsis,
                )
            }
            Icon(painterResource(R.drawable.ic_expand_more_24dp), contentDescription = null)
        }
    }
}

@Composable
private fun SubscriptionCardView(card: SubscriptionCard, refreshing: Boolean, locale: Locale, onRefresh: () -> Unit) {
    val scheme = MaterialTheme.colorScheme
    Card(
        shape = RoundedCornerShape(16.dp),
        colors = CardDefaults.cardColors(containerColor = scheme.surfaceContainerLowest),
        modifier = Modifier.fillMaxWidth(),
    ) {
        Column(Modifier.padding(16.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Text(card.title, style = MaterialTheme.typography.titleMedium, modifier = Modifier.weight(1f), maxLines = 2, overflow = TextOverflow.Ellipsis)
                if (refreshing) {
                    CircularProgressIndicator(Modifier.size(20.dp), strokeWidth = 2.dp)
                } else {
                    IconButton(onClick = onRefresh) {
                        Icon(painterResource(R.drawable.ic_cloud_download_24dp), contentDescription = stringResource(R.string.gz_sub_refresh))
                    }
                }
            }
            when (val u = HomeFormat.usage(card.meta)) {
                Usage.Unknown -> Text(stringResource(R.string.gz_sub_usage_unknown), style = MaterialTheme.typography.bodyMedium)
                is Usage.NoCap -> Text(stringResource(R.string.gz_sub_used_no_cap, HomeFormat.bytes(u.usedBytes, locale)), style = MaterialTheme.typography.bodyMedium)
                is Usage.Capped -> {
                    Text(
                        stringResource(R.string.gz_sub_used_of, HomeFormat.bytes(u.usedBytes, locale), HomeFormat.bytes(u.totalBytes, locale)),
                        style = MaterialTheme.typography.bodyMedium,
                    )
                    Spacer(Modifier.height(6.dp))
                    LinearProgressIndicator(
                        progress = { u.fraction },
                        color = if (u.fraction > 0.9f) scheme.tertiary else scheme.primary,
                        modifier = Modifier.fillMaxWidth().height(6.dp).clip(RoundedCornerShape(3.dp)),
                    )
                    if (u.overCap) Text(stringResource(R.string.gz_sub_over_cap), color = scheme.error, style = MaterialTheme.typography.bodySmall)
                }
            }
            Spacer(Modifier.height(6.dp))
            val expiryText = when (val e = HomeFormat.expiry(card.meta, System.currentTimeMillis())) {
                Expiry.Unknown -> stringResource(R.string.gz_sub_expiry_unknown)
                is Expiry.Expired -> stringResource(R.string.gz_sub_expired, formatDate(e.epochSec * 1000, locale))
                is Expiry.Today -> stringResource(R.string.gz_sub_expires_today)
                is Expiry.InDays -> stringResource(R.string.gz_sub_expires_in, e.days.toInt(), formatDate(e.epochSec * 1000, locale))
            }
            Text(expiryText, style = MaterialTheme.typography.bodyMedium)
            Spacer(Modifier.height(6.dp))
            Text(
                if (card.lastUpdatedMs > 0) stringResource(R.string.gz_sub_updated_at, formatDateTime(card.lastUpdatedMs, locale))
                else stringResource(R.string.gz_sub_never_updated),
                style = MaterialTheme.typography.bodySmall,
                color = scheme.onSurfaceVariant,
            )
        }
    }
}

private fun icuLocale(locale: Locale): ULocale =
    if (locale.language == "fa") ULocale("fa_IR@calendar=persian") else ULocale.forLocale(locale)

private fun formatDate(ms: Long, locale: Locale): String =
    DateFormat.getDateInstance(DateFormat.MEDIUM, icuLocale(locale)).format(Date(ms))

private fun formatDateTime(ms: Long, locale: Locale): String =
    DateFormat.getDateTimeInstance(DateFormat.MEDIUM, DateFormat.SHORT, icuLocale(locale)).format(Date(ms))

/** First run without a subscription: paste, scan or buy, each one tap. */
@Composable
private fun EmptyState(adding: Boolean, onPaste: () -> Unit, onScan: () -> Unit, onManual: () -> Unit, onBuy: () -> Unit) {
    Column(horizontalAlignment = Alignment.CenterHorizontally, modifier = Modifier.padding(top = 24.dp)) {
        Image(
            painterResource(R.drawable.gozar_mark),
            contentDescription = null,
            colorFilter = ColorFilter.tint(MaterialTheme.colorScheme.primary),
            modifier = Modifier.size(96.dp),
        )
        Spacer(Modifier.height(20.dp))
        Text(stringResource(R.string.gz_empty_title), style = MaterialTheme.typography.titleLarge, textAlign = TextAlign.Center)
        Spacer(Modifier.height(8.dp))
        Text(stringResource(R.string.gz_empty_body), style = MaterialTheme.typography.bodyMedium, textAlign = TextAlign.Center, color = MaterialTheme.colorScheme.onSurfaceVariant)
        Spacer(Modifier.height(24.dp))
        if (adding) {
            CircularProgressIndicator()
            Spacer(Modifier.height(8.dp))
            Text(stringResource(R.string.gz_adding), style = MaterialTheme.typography.bodyMedium)
            return@Column
        }
        Button(onClick = onPaste, modifier = Modifier.fillMaxWidth()) {
            Icon(painterResource(R.drawable.gz_ic_paste), contentDescription = null, modifier = Modifier.size(20.dp))
            Spacer(Modifier.width(8.dp))
            Text(stringResource(R.string.gz_empty_paste))
        }
        Spacer(Modifier.height(10.dp))
        OutlinedButton(onClick = onScan, modifier = Modifier.fillMaxWidth()) {
            Icon(painterResource(R.drawable.ic_scan_24dp), contentDescription = null, modifier = Modifier.size(20.dp))
            Spacer(Modifier.width(8.dp))
            Text(stringResource(R.string.gz_add_scan))
        }
        TextButton(onClick = onManual) { Text(stringResource(R.string.gz_empty_manual)) }
        Spacer(Modifier.height(20.dp))
        BadgeRow(R.drawable.gz_ic_bot, MaterialTheme.colorScheme.tertiary, stringResource(R.string.gz_empty_no_sub), stringResource(R.string.gz_support_shop_desc), "@${TgLink.BOT.username}", onBuy)
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun ServerSheet(state: HomeUiState, onPick: (String) -> Unit, onAuto: () -> Unit, onDismiss: () -> Unit) {
    ModalBottomSheet(onDismissRequest = onDismiss) {
        Text(stringResource(R.string.gz_server_pick), style = MaterialTheme.typography.titleMedium, modifier = Modifier.padding(horizontal = 20.dp, vertical = 8.dp))
        LazyColumn(Modifier.navigationBarsPadding().padding(bottom = 16.dp)) {
            item(key = "auto") {
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    modifier = Modifier
                        .fillMaxWidth()
                        .selectable(selected = state.autoSelect, role = Role.RadioButton, onClick = onAuto)
                        .padding(horizontal = 12.dp, vertical = 6.dp),
                ) {
                    RadioButton(selected = state.autoSelect, onClick = null)
                    Spacer(Modifier.width(8.dp))
                    Column {
                        Text(stringResource(R.string.gz_auto), style = MaterialTheme.typography.bodyLarge, fontWeight = FontWeight.Medium)
                        Text(stringResource(R.string.gz_auto_desc), style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                }
            }
            items(state.primary?.servers.orEmpty(), key = { it.guid }) { s ->
                val selected = !state.autoSelect && s.guid == state.selectedGuid
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    modifier = Modifier
                        .fillMaxWidth()
                        .selectable(selected = selected, role = Role.RadioButton, onClick = { onPick(s.guid) })
                        .padding(horizontal = 12.dp, vertical = 6.dp),
                ) {
                    RadioButton(selected = selected, onClick = null)
                    Spacer(Modifier.width(8.dp))
                    Column {
                        Text(s.name, style = MaterialTheme.typography.bodyLarge)
                        Text(s.detail, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                }
            }
        }
    }
}

@Composable
private fun AddDialog(adding: Boolean, actions: HomeActions, onDismiss: () -> Unit) {
    var url by rememberSaveable { mutableStateOf("") }
    AlertDialog(
        onDismissRequest = { if (!adding) onDismiss() },
        title = { Text(stringResource(R.string.gz_add_title)) },
        text = {
            Column {
                OutlinedTextField(
                    value = url,
                    onValueChange = { url = it },
                    placeholder = { Text(stringResource(R.string.gz_add_hint)) },
                    singleLine = true,
                    // Links are Latin; keep them left-to-right inside the RTL dialog.
                    textStyle = androidx.compose.material3.LocalTextStyle.current.copy(textDirection = androidx.compose.ui.text.style.TextDirection.Ltr),
                    enabled = !adding,
                    modifier = Modifier.fillMaxWidth(),
                )
                Spacer(Modifier.height(8.dp))
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedButton(onClick = { url = actions.pasteFromClipboard() }, enabled = !adding) {
                        Icon(painterResource(R.drawable.ic_copy), contentDescription = null, modifier = Modifier.size(18.dp))
                        Spacer(Modifier.width(4.dp))
                        Text(stringResource(R.string.gz_add_paste))
                    }
                    OutlinedButton(onClick = { actions.scanQr { r -> if (!r.isNullOrBlank()) url = r } }, enabled = !adding) {
                        Icon(painterResource(R.drawable.ic_scan_24dp), contentDescription = null, modifier = Modifier.size(18.dp))
                        Spacer(Modifier.width(4.dp))
                        Text(stringResource(R.string.gz_add_scan))
                    }
                }
            }
        },
        confirmButton = {
            Button(onClick = { actions.add(url) { ok -> if (ok) onDismiss() } }, enabled = !adding && url.isNotBlank()) {
                if (adding) CircularProgressIndicator(Modifier.size(18.dp), strokeWidth = 2.dp, color = MaterialTheme.colorScheme.onPrimary)
                else Text(stringResource(R.string.gz_add_submit))
            }
        },
        dismissButton = { TextButton(onClick = onDismiss, enabled = !adding) { Text(stringResource(R.string.gz_add_cancel)) } },
    )
}

/** Opening motion: Persian logo, then the English bird logo; under 2 s, skippable by tap. */
@Composable
fun SplashOverlay(phase: Int, onSkip: () -> Unit) {
    AnimatedVisibility(visible = phase < 3, enter = fadeIn(tween(0)), exit = fadeOut(tween(350))) {
        Box(
            contentAlignment = Alignment.Center,
            modifier = Modifier
                .fillMaxSize()
                .background(MaterialTheme.colorScheme.background)
                .clickable(onClick = onSkip),
        ) {
            val tint = ColorFilter.tint(MaterialTheme.colorScheme.primary)
            AnimatedVisibility(visible = phase == 1, enter = fadeIn(tween(350)), exit = fadeOut(tween(250))) {
                Image(painterResource(R.drawable.gozar_logo_fa), contentDescription = null, colorFilter = tint, modifier = Modifier.width(200.dp))
            }
            AnimatedVisibility(visible = phase == 2, enter = fadeIn(tween(350)), exit = fadeOut(tween(250))) {
                Image(painterResource(R.drawable.gozar_logo_en), contentDescription = stringResource(R.string.gz_brand_line), colorFilter = tint, modifier = Modifier.width(240.dp))
            }
        }
    }
}

