package com.v2ray.ang.gozar.ui

import android.content.Intent
import android.net.VpnService
import android.os.Build
import android.os.Bundle
import androidx.activity.compose.BackHandler
import androidx.activity.result.contract.ActivityResultContracts
import androidx.activity.viewModels
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.Box
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.runtime.withFrameNanos
import androidx.core.view.WindowCompat
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.lifecycleScope
import androidx.lifecycle.repeatOnLifecycle
import com.v2ray.ang.AngApplication
import com.v2ray.ang.core.LauncherManager
import com.v2ray.ang.enums.PermissionType
import com.v2ray.ang.handler.AppLocaleManager
import com.v2ray.ang.handler.SettingsManager
import com.v2ray.ang.ui.base.HelperBaseComponentActivity
import com.v2ray.ang.ui.main.MainActivity
import com.v2ray.ang.ui.main.MainRepository
import com.v2ray.ang.util.Utils
import com.v2ray.ang.extension.toastError
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

/** gozar's customer-facing home. The upstream screen stays reachable as "advanced". */
class GozarHomeActivity : HelperBaseComponentActivity() {

    private val viewModel: HomeViewModel by viewModels {
        HomeViewModel.Factory(application, MainRepository(application as AngApplication))
    }

    private var playSplash = false

    private val requestVpnPermission =
        registerForActivityResult(ActivityResultContracts.StartActivityForResult()) {
            if (it.resultCode == RESULT_OK) startTunnel() else viewModel.onStartBlocked()
        }

    private val advancedLauncher =
        registerForActivityResult(ActivityResultContracts.StartActivityForResult()) { viewModel.reload() }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        // Persian is the primary UI language; applied once, changeable later in advanced settings.
        if (GozarPrefs.consumeLocaleDefault()) AppLocaleManager.setApplicationLanguage("fa")
        playSplash = savedInstanceState == null
        openNews.value = intent?.hasExtra(com.v2ray.ang.gozar.news.NewsSync.EXTRA_OPEN_NEWS) == true
        com.v2ray.ang.gozar.news.NewsSync.schedule(applicationContext)
        com.v2ray.ang.gozar.AccountAlerts.schedule(applicationContext)

        lifecycleScope.launch {
            repeatOnLifecycle(Lifecycle.State.STARTED) {
                launch {
                    // Ask for notifications after the first real connection, when their value is clear
                    // (channel messages, renewal reminders), instead of on the very first screen.
                    viewModel.state.collect { s ->
                        if (s.conn is ConnState.Connected && !GozarPrefs.notificationsAsked) {
                            GozarPrefs.notificationsAsked = true
                            checkAndRequestPermission(PermissionType.POST_NOTIFICATIONS) {}
                        }
                    }
                }
                launch {
                    viewModel.commands.collect { cmd ->
                        when (cmd) {
                            HomeCommand.StartTunnel -> requestStart()
                            HomeCommand.RestartTunnel -> LauncherManager.restartService(this@GozarHomeActivity)
                        }
                    }
                }
            }
        }
    }

    private val openNews = androidx.compose.runtime.mutableStateOf(false)

    override fun onNewIntent(intent: android.content.Intent) {
        super.onNewIntent(intent)
        if (intent.hasExtra(com.v2ray.ang.gozar.news.NewsSync.EXTRA_OPEN_NEWS)) openNews.value = true
    }

    override fun onStart() {
        super.onStart()
        viewModel.reload()
        viewModel.onVisible()
    }

    override fun onStop() {
        viewModel.onHidden()
        super.onStop()
    }

    @Composable
    override fun ScreenContent() {
        val state by viewModel.state.collectAsStateWithLifecycle()
        val dark = when (state.themeMode) {
            ThemeMode.SYSTEM -> isSystemInDarkTheme()
            ThemeMode.LIGHT -> false
            ThemeMode.DARK -> true
        }
        SideEffect {
            // System bar icons follow the in-app theme, which may differ from the system theme.
            WindowCompat.getInsetsController(window, window.decorView).apply {
                isAppearanceLightStatusBars = !dark
                isAppearanceLightNavigationBars = !dark
            }
        }
        GozarTheme(dark = dark) {
            BackHandler { moveTaskToBack(false) }
            var phase by rememberSaveable { mutableIntStateOf(if (playSplash) 0 else 3) }
            LaunchedEffect(Unit) {
                if (phase < 3) {
                    withFrameNanos { } // start after the first frame is on screen, not during cold start
                    phase = 1; delay(850)
                    phase = 2; delay(900)
                    phase = 3
                }
            }
            Box {
                HomeScreen(state, actions, showGuideInitially = phase >= 3 && !GozarPrefs.guideSeen, openNews = openNews.value)
                SplashOverlay(phase) { phase = 3 }
            }
        }
    }

    private val actions = object : HomeActions {
        override fun toggle() {
            if (viewModel.state.value.isRunning) {
                viewModel.onStopRequested()
                LauncherManager.stopService(this@GozarHomeActivity)
            } else {
                viewModel.connect()
            }
        }

        override fun recheck() = viewModel.recheck()

        override fun selectServer(guid: String) {
            if (viewModel.selectServer(guid)) LauncherManager.restartService(this@GozarHomeActivity)
        }

        override fun refresh() = viewModel.refreshPrimary()

        override fun add(url: String, onDone: (Boolean) -> Unit) = viewModel.addSubscription(url, onDone)

        // Clipboard is read only on this explicit tap.
        override fun pasteFromClipboard(): String = runCatching { Utils.getClipboard(this@GozarHomeActivity) }
            .getOrDefault("").takeIf { it != "null" }.orEmpty().trim()

        override fun scanQr(onResult: (String?) -> Unit) = launchQRCodeScanner(onResult)

        override fun openLink(link: TgLink) = link.open(this@GozarHomeActivity)

        override fun openAdvanced() {
            advancedLauncher.launch(Intent(this@GozarHomeActivity, MainActivity::class.java))
        }

        override fun setTheme(mode: ThemeMode) = viewModel.setThemeMode(mode)

        override fun setAutoSelect(enabled: Boolean) = viewModel.setAutoSelect(enabled)

        override fun setLanguage(code: String) = AppLocaleManager.setApplicationLanguage(code)

        override fun setTechnicalMode(enabled: Boolean) = viewModel.setTechnicalMode(enabled)

        override fun setIranDirect(enabled: Boolean) = viewModel.setIranDirect(enabled)

        override fun setTelegramHelper(on: Boolean) {
            if (on) com.v2ray.ang.gozar.tg.TgHelperService.start(this@GozarHomeActivity)
            else com.v2ray.ang.gozar.tg.TgHelperService.stop(this@GozarHomeActivity)
        }

        override fun telegramHelperOn(): Boolean = com.v2ray.ang.gozar.tg.TgHelperService.running

        override fun addTelegramProxy() {
            // Telegram shows its own "Enable proxy" confirmation for this link.
            runCatching {
                startActivity(android.content.Intent(android.content.Intent.ACTION_VIEW, android.net.Uri.parse(com.v2ray.ang.gozar.tg.TgHelperPrefs.link)))
            }.onFailure { toastError(com.v2ray.ang.R.string.gz_tg_no_telegram) }
        }

        override fun openPost(url: String) = com.v2ray.ang.util.Utils.openUri(this@GozarHomeActivity, url)

        override fun newsOpened() {
            openNews.value = false
            viewModel.markNewsRead()
        }

        override fun guideClosed() {
            GozarPrefs.guideSeen = true
        }

        override fun fix(fix: Fix) {
            when (fix) {
                Fix.RENEW -> TgLink.BOT.open(this@GozarHomeActivity)
                Fix.REFRESH -> viewModel.refreshPrimary()
                Fix.RETRY -> viewModel.connect()
                else -> Unit // sheets are opened by the screen itself
            }
        }

        override fun setStartOnBoot(enabled: Boolean) = viewModel.setStartOnBoot(enabled)

        override fun openAlwaysOnSettings() {
            runCatching { startActivity(Intent(android.provider.Settings.ACTION_VPN_SETTINGS)) }
                .onFailure { toastError(com.v2ray.ang.R.string.gz_always_on_unavailable) }
        }

        override fun bypassSaved(count: Int) = viewModel.onBypassSaved(count)

        override fun helperSheetClosed() = viewModel.refreshHelperState()

        override fun customWorker(): String = com.v2ray.ang.gozar.tg.TgHelperPrefs.customWorker

        override fun setCustomWorker(address: String): Boolean {
            val ok = com.v2ray.ang.gozar.tg.TgHelperPrefs.setCustomWorker(address)
            if (ok && com.v2ray.ang.gozar.tg.TgHelperService.running) {
                // Restart so the running helper picks up the new Worker list.
                com.v2ray.ang.gozar.tg.TgHelperService.stop(this@GozarHomeActivity)
                com.v2ray.ang.gozar.tg.TgHelperService.start(this@GozarHomeActivity)
            }
            return ok
        }
    }

    private fun requestStart() {
        if (!SettingsManager.isVpnMode()) {
            startTunnel()
            return
        }
        val intent = VpnService.prepare(this)
        if (intent == null) startTunnel() else requestVpnPermission.launch(intent)
    }

    private fun startTunnel() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.CINNAMON_BUN) {
            checkAndRequestPermission(PermissionType.ACCESS_LOCAL_NETWORK) {}
        }
        LauncherManager.startService(this)
    }
}
