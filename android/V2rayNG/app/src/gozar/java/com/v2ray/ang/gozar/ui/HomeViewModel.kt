package com.v2ray.ang.gozar.ui

import android.app.Application
import androidx.lifecycle.ViewModel
import androidx.lifecycle.ViewModelProvider
import androidx.lifecycle.viewModelScope
import com.v2ray.ang.AppConfig
import com.v2ray.ang.R
import com.v2ray.ang.dto.TestServiceMessage
import com.v2ray.ang.dto.entities.SubscriptionCache
import com.v2ray.ang.dto.entities.SubscriptionItem
import com.v2ray.ang.gozar.SubscriptionMetaStore
import com.v2ray.ang.gozar.news.NewsStore
import com.v2ray.ang.gozar.news.NewsSync
import com.v2ray.ang.handler.AngConfigManager
import com.v2ray.ang.handler.MmkvManager
import com.v2ray.ang.enums.RoutingType
import com.v2ray.ang.handler.SettingsManager
import com.v2ray.ang.handler.SpeedtestManager
import com.v2ray.ang.ui.base.BaseViewModel
import com.v2ray.ang.ui.main.MainDataSource
import com.v2ray.ang.ui.main.MainServiceEvent
import com.v2ray.ang.util.Utils
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.receiveAsFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import kotlinx.coroutines.withTimeoutOrNull
import java.net.URI
import java.util.UUID

/** Work the ViewModel needs an Activity for (VPN consent, service start). */
sealed interface HomeCommand {
    data object StartTunnel : HomeCommand
    data object RestartTunnel : HomeCommand
}

class HomeViewModel(
    application: Application,
    private val dataSource: MainDataSource,
) : BaseViewModel(application) {

    private val _state = MutableStateFlow(
        HomeUiState(
            autoSelect = GozarPrefs.autoSelect,
            themeMode = GozarPrefs.themeMode,
            technicalMode = GozarPrefs.technicalMode,
            iranDirect = GozarPrefs.iranDirect,
            startOnBoot = MmkvManager.decodeStartOnBoot(),
            bypassAppCount = BypassApps.selected().size,
        )
    )
    val state: StateFlow<HomeUiState> = _state.asStateFlow()

    private val _commands = Channel<HomeCommand>(Channel.BUFFERED)
    val commands = _commands.receiveAsFlow()

    private var verifyRequest: Pair<String, CompletableDeferred<Long>>? = null
    private var bulkRequest: BulkTest? = null
    private var qualityJob: Job? = null
    private var lastQualityCheckMs = 0L

    private class BulkTest(val id: String, val done: CompletableDeferred<Map<String, Long>>) {
        val results = LinkedHashMap<String, Long>()
    }

    /**
     * Geo rule files (geoip/geosite, bundled slim in the gozar flavor) must be in the core's asset
     * folder before the first start. Upstream copies them from its MainActivity, which gozar
     * does not show, so a fresh install could not connect without this.
     */
    private val assetsReady: Job = viewModelScope.launch(Dispatchers.IO) { dataSource.initAssets() }

    init {
        if (!GozarPrefs.routingApplied) applyRouting(GozarPrefs.iranDirect)
        viewModelScope.launch { dataSource.mainServiceEvent.collect(::onServiceEvent) }
        reload()
    }

    override fun onCleared() {
        dataSource.close()
        super.onCleared()
    }

    // ---------- settings ----------

    fun setThemeMode(mode: ThemeMode) {
        GozarPrefs.themeMode = mode
        _state.update { it.copy(themeMode = mode) }
    }

    /** Iran-direct vs all-through-server routing; restarts the tunnel when running. */
    fun setIranDirect(enabled: Boolean) {
        GozarPrefs.iranDirect = enabled
        _state.update { it.copy(iranDirect = enabled) }
        applyRouting(enabled)
        if (_state.value.isRunning) _commands.trySend(HomeCommand.RestartTunnel)
    }

    private fun applyRouting(iranDirect: Boolean) {
        SettingsManager.resetRoutingRulesetsFromPresets(app, if (iranDirect) RoutingType.WHITE_IRAN else RoutingType.GLOBAL)
        GozarPrefs.routingApplied = true
    }

    fun setTechnicalMode(enabled: Boolean) {
        GozarPrefs.technicalMode = enabled
        _state.update { it.copy(technicalMode = enabled) }
    }

    fun setAutoSelect(enabled: Boolean) {
        GozarPrefs.autoSelect = enabled
        _state.update { it.copy(autoSelect = enabled) }
        if (enabled && _state.value.isRunning) viewModelScope.launch { checkQuality(force = true) }
    }

    // ---------- connect / disconnect ----------

    /** Connect pressed. With auto-select, the best server is chosen before the tunnel starts. */
    fun connect() {
        val online = deviceOnline()
        _state.update { it.copy(lastFailure = null, deviceOnline = online) }
        if (!online) {
            _state.update { it.copy(conn = ConnState.Error(null)) }
            return
        }
        if (!_state.value.autoSelect) {
            _state.update { it.copy(conn = ConnState.Connecting) }
            viewModelScope.launch {
                assetsReady.join()
                _commands.trySend(HomeCommand.StartTunnel)
            }
            return
        }
        _state.update { it.copy(conn = ConnState.Selecting) }
        viewModelScope.launch {
            assetsReady.join()
            val best = pickBest()
            if (best == null) {
                _state.update { it.copy(conn = ConnState.Error(null), lastFailure = Failure.NO_WORKING_SERVER, deviceOnline = deviceOnline()) }
                return@launch
            }
            applySelection(best)
            _state.update { it.copy(conn = ConnState.Connecting) }
            _commands.trySend(HomeCommand.StartTunnel)
        }
    }

    fun onStopRequested() {
        cancelBulk()
        _state.update { it.copy(conn = ConnState.Disconnecting, lastFailure = null) }
    }

    /** VPN consent was refused or cancelled. */
    fun onStartBlocked() = _state.update { it.copy(conn = ConnState.Disconnected, lastFailure = Failure.PERMISSION) }

    /** The phone's own network (outside the tunnel: gozar's UID bypasses its VPN). */
    private fun deviceOnline(): Boolean {
        val cm = app.getSystemService(android.net.ConnectivityManager::class.java) ?: return true
        val net = cm.activeNetwork ?: return false
        // Not VALIDATED: Android's connectivity check host is often filtered in Iran even when online.
        return cm.getNetworkCapabilities(net)?.hasCapability(android.net.NetworkCapabilities.NET_CAPABILITY_INTERNET) == true
    }

    fun refreshHelperState() = _state.update { it.copy(telegramHelperOn = com.v2ray.ang.gozar.tg.TgHelperService.running) }

    // ---------- start on boot / per-app ----------

    fun setStartOnBoot(enabled: Boolean) {
        MmkvManager.encodeStartOnBoot(enabled)
        _state.update { it.copy(startOnBoot = enabled) }
    }

    /** The simple per-app list changed; the VPN applies it on its next start. */
    fun onBypassSaved(count: Int) {
        _state.update { it.copy(bypassAppCount = count) }
        if (_state.value.isRunning) _commands.trySend(HomeCommand.RestartTunnel)
    }

    fun recheck() {
        if (_state.value.isRunning) viewModelScope.launch { verify() }
    }

    /** Called when the screen becomes visible: re-evaluate if due, then keep checking while visible. */
    fun onVisible() {
        qualityJob?.cancel()
        qualityJob = viewModelScope.launch {
            while (true) {
                checkQuality(force = false)
                delay(AutoSelect.CHECK_INTERVAL_MS)
            }
        }
    }

    fun onHidden() {
        qualityJob?.cancel()
        qualityJob = null
    }

    private fun onServiceEvent(event: MainServiceEvent) {
        when (event) {
            MainServiceEvent.StateRunning -> if (!_state.value.isRunning) viewModelScope.launch { verify() }
            MainServiceEvent.StateStartSuccess -> viewModelScope.launch { verify() }
            MainServiceEvent.StateNotRunning, MainServiceEvent.StateStopSuccess -> {
                verifyRequest?.second?.complete(-1)
                verifyRequest = null
                _state.update { it.copy(conn = ConnState.Disconnected, rawPingMs = null) }
            }
            is MainServiceEvent.StateStartFailure ->
                _state.update { it.copy(conn = ConnState.Error(event.message), lastFailure = Failure.START, deviceOnline = deviceOnline()) }
            is MainServiceEvent.MeasureDelayResult -> verifyRequest?.takeIf { it.first == event.requestId }?.let {
                verifyRequest = null
                it.second.complete(event.result.delayMillis)
            }
            is MainServiceEvent.MeasureDelayCancelled -> verifyRequest?.takeIf { it.first == event.requestId }?.let {
                verifyRequest = null
                it.second.complete(-1)
            }
            is MainServiceEvent.MeasureConfigSuccess -> bulkRequest?.takeIf { it.id == event.requestId }
                ?.results?.put(event.result.guid, event.result.delayMillis)
            is MainServiceEvent.MeasureConfigFinish -> bulkRequest?.takeIf { it.id == event.requestId }?.let {
                it.done.complete(it.results.toMap())
            }
            is MainServiceEvent.MeasureConfigCancelled -> bulkRequest?.takeIf { it.id == event.requestId }?.let {
                it.done.complete(it.results.toMap())
            }
            else -> Unit
        }
    }

    /**
     * Real reachability check through the tunnel (core HTTP probe) plus a raw TCP ping to the
     * server. Returns the real delay (<= 0 on failure).
     */
    private suspend fun verify(): Long {
        val id = UUID.randomUUID().toString()
        val done = CompletableDeferred<Long>()
        verifyRequest = id to done
        _state.update { it.copy(conn = ConnState.Verifying) }
        dataSource.testCurrentServerRealPing(id)
        val raw = viewModelScope.launch { measureRawPing() }
        val delayMs = withTimeoutOrNull(VERIFY_TIMEOUT_MS) { done.await() } ?: -1L
        raw.join()
        if (!_state.value.isRunning) return delayMs // stopped meanwhile
        _state.update {
            if (delayMs > 0) it.copy(conn = ConnState.Connected(delayMs), lastFailure = null)
            else it.copy(conn = ConnState.NoInternet, deviceOnline = deviceOnline())
        }
        if (delayMs > 0) syncNews()
        return delayMs
    }

    /** TCP connect time to the selected server. The app's own sockets bypass the tunnel. */
    private suspend fun measureRawPing() {
        val guid = _state.value.selectedGuid ?: return
        val ms = withContext(Dispatchers.IO) {
            val p = dataSource.decodeServerConfig(guid) ?: return@withContext -1L
            val host = p.server ?: return@withContext -1L
            val port = p.serverPort?.toIntOrNull() ?: return@withContext -1L
            SpeedtestManager.socketConnectTime(host, port, RAW_PING_TIMEOUT_MS)
        }
        _state.update { it.copy(rawPingMs = ms.takeIf { v -> v > 0 }) }
    }

    /** Auto mode only: re-test while connected and move to a clearly better server. */
    private suspend fun checkQuality(force: Boolean) {
        val s = _state.value
        if (!s.autoSelect || s.conn !is ConnState.Connected && s.conn !is ConnState.NoInternet) return
        val now = System.currentTimeMillis()
        if (!force && now - lastQualityCheckMs < AutoSelect.CHECK_INTERVAL_MS) return
        lastQualityCheckMs = now
        val currentDelay = verify()
        val candidates = runBulkTest() ?: return
        val order = _state.value.primary?.servers?.map { it.guid }.orEmpty()
        val best = AutoSelect.best(candidates, order)
        val current = _state.value.selectedGuid
        if (AutoSelect.shouldSwitch(current, currentDelay, best, best?.let(candidates::get), GozarPrefs.lastSwitchAtMs, now)) {
            GozarPrefs.lastSwitchAtMs = now
            applySelection(best!!)
            toast(localizedContext.getString(R.string.gz_auto_switched, _state.value.selectedName.orEmpty()))
            _state.update { it.copy(conn = ConnState.Connecting) }
            _commands.trySend(HomeCommand.RestartTunnel)
        }
    }

    private suspend fun pickBest(): String? {
        val results = runBulkTest() ?: return null
        val order = _state.value.primary?.servers?.map { it.guid }.orEmpty()
        return AutoSelect.best(results, order)
    }

    /** Runs the core's real-delay test over every server of the primary subscription (bounded). */
    private suspend fun runBulkTest(): Map<String, Long>? {
        val sub = _state.value.primary ?: return null
        if (sub.servers.isEmpty()) return null
        cancelBulk()
        val test = BulkTest(UUID.randomUUID().toString(), CompletableDeferred())
        bulkRequest = test
        dataSource.sendMsg2TestService(
            TestServiceMessage(key = AppConfig.MSG_MEASURE_CONFIG_START, subscriptionId = sub.id),
            test.id,
        )
        val result = withTimeoutOrNull(BULK_TIMEOUT_MS) { test.done.await() } ?: test.results.toMap()
        if (bulkRequest === test) bulkRequest = null
        return result
    }

    private fun cancelBulk() {
        bulkRequest?.let {
            dataSource.cancelAllPing()
            it.done.complete(it.results.toMap())
        }
        bulkRequest = null
    }

    private suspend fun applySelection(guid: String) {
        withContext(Dispatchers.IO) { dataSource.setSelectServer(guid) }
        reloadNow()
    }

    // ---------- channel news ----------

    /** Fetches the channel through the tunnel after each successful connect (owner decision). */
    fun syncNews() {
        viewModelScope.launch(Dispatchers.IO) {
            NewsSync.syncNow(app)
            loadNews()
        }
    }

    private fun loadNews() = _state.update {
        it.copy(news = NewsStore.posts(), newsUnread = NewsStore.unreadCount(), newsSyncedMs = NewsStore.lastSyncMs)
    }

    fun markNewsRead() {
        NewsStore.markAllRead()
        loadNews()
    }

    // ---------- data ----------

    fun reload() {
        refreshHelperState()
        viewModelScope.launch { reloadNow() }
        loadNews()
        viewModelScope.launch(Dispatchers.IO) { com.v2ray.ang.gozar.AccountAlerts.check(app) }
    }

    private suspend fun reloadNow() {
        val snapshot = withContext(Dispatchers.IO) { loadSnapshot() }
        _state.update {
            it.copy(
                loaded = true,
                selectedGuid = snapshot.selectedGuid,
                selectedName = snapshot.selectedName,
                primary = snapshot.primary,
                otherSubscriptionCount = snapshot.others,
            )
        }
    }

    private data class Snapshot(val selectedGuid: String?, val selectedName: String?, val primary: SubscriptionCard?, val others: Int)

    private fun loadSnapshot(): Snapshot {
        // Upstream always keeps an empty built-in group; showing it as "Default" confused new users.
        val subs = MmkvManager.decodeSubscriptions()
            .filter { it.subscription.url.isNotBlank() || dataSource.getServerGuidList(it.guid).isNotEmpty() }
        var selected = dataSource.getSelectServer()?.takeIf { dataSource.decodeServerConfig(it) != null }
        val selectedSub = selected?.let { dataSource.decodeServerConfig(it)?.subscriptionId }
        val primarySub = subs.firstOrNull { it.guid == selectedSub } ?: subs.firstOrNull()
        val card = primarySub?.let { toCard(it) }
        if (selected == null && card != null && card.servers.isNotEmpty()) {
            selected = card.servers.first().guid
            dataSource.setSelectServer(selected)
        }
        val name = selected?.let { dataSource.decodeServerConfig(it)?.remarks }
        return Snapshot(selected, name, card, (subs.size - 1).coerceAtLeast(0))
    }

    private fun toCard(sub: SubscriptionCache): SubscriptionCard {
        val meta = SubscriptionMetaStore.get(sub.guid)
        val servers = dataSource.getServerGuidList(sub.guid).mapNotNull { guid ->
            dataSource.decodeServerConfig(guid)?.let { p ->
                ServerOption(guid, p.remarks.ifBlank { p.server.orEmpty() }, AngConfigManager.generateDescription(p))
            }
        }
        return SubscriptionCard(
            id = sub.guid,
            title = meta?.title ?: sub.subscription.remarks,
            lastUpdatedMs = sub.subscription.lastUpdated,
            meta = meta,
            servers = servers,
        )
    }

    /** Manual pick from the list. Choosing a server turns auto-select off. */
    fun selectServer(guid: String): Boolean {
        if (_state.value.autoSelect) setAutoSelect(false)
        if (guid == _state.value.selectedGuid) return false
        dataSource.setSelectServer(guid)
        reload()
        return _state.value.isRunning
    }

    // ---------- subscriptions ----------

    fun refreshPrimary() {
        val card = _state.value.primary ?: return
        if (_state.value.refreshing) return
        _state.update { it.copy(refreshing = true) }
        viewModelScope.launch {
            val result = withContext(Dispatchers.IO) {
                val sub = MmkvManager.decodeSubscription(card.id) ?: return@withContext null
                val keep = rememberSelection()
                dataSource.updateConfigViaSub(SubscriptionCache(card.id, sub)).also { restoreSelection(keep) }
            }
            _state.update { it.copy(refreshing = false) }
            if (result != null && result.successCount > 0) {
                toastSuccess(localizedContext.getString(R.string.gz_sub_refresh_ok, result.configCount))
            } else {
                toastError(R.string.gz_sub_refresh_failed)
            }
            reloadNow()
        }
    }

    /** Adds a subscription only if its first fetch yields valid servers; otherwise nothing is kept. */
    fun addSubscription(rawUrl: String, onDone: (Boolean) -> Unit) {
        val url = rawUrl.trim()
        if (!Utils.isValidSubUrl(url) || !url.startsWith("https://", ignoreCase = true)) {
            toastError(R.string.gz_add_invalid)
            onDone(false)
            return
        }
        if (MmkvManager.decodeSubscriptions().any { it.subscription.url == url }) {
            toastError(R.string.gz_add_exists)
            onDone(false)
            return
        }
        _state.update { it.copy(adding = true) }
        viewModelScope.launch {
            val count = withContext(Dispatchers.IO) {
                val guid = Utils.getUuid()
                val item = SubscriptionItem(remarks = defaultName(url), url = url)
                MmkvManager.encodeSubscription(guid, item)
                val result = dataSource.updateConfigViaSub(SubscriptionCache(guid, item))
                if (result.successCount > 0) {
                    if (_state.value.selectedGuid == null) {
                        dataSource.getServerGuidList(guid).firstOrNull()?.let(dataSource::setSelectServer)
                    }
                    result.configCount
                } else {
                    MmkvManager.removeSubscription(guid)
                    -1
                }
            }
            _state.update { it.copy(adding = false) }
            if (count > 0) toastSuccess(localizedContext.getString(R.string.gz_add_ok, count)) else toastError(R.string.gz_add_failed)
            reloadNow()
            onDone(count > 0)
        }
    }

    private fun defaultName(url: String): String =
        runCatching { URI(url).host }.getOrNull()?.substringBefore('.')?.ifBlank { null }
            ?: localizedContext.getString(R.string.gz_sub_title_fallback)

    /** Server GUIDs are regenerated on refresh; keep the choice by its visible identity. */
    private fun rememberSelection(): Triple<String, String?, String?>? =
        dataSource.getSelectServer()?.let(dataSource::decodeServerConfig)?.let { Triple(it.remarks, it.server, it.serverPort) }

    private fun restoreSelection(keep: Triple<String, String?, String?>?) {
        if (keep == null) return
        val current = dataSource.getSelectServer()
        if (current != null && dataSource.decodeServerConfig(current) != null) return
        val match = MmkvManager.decodeAllServerList().firstOrNull { guid ->
            dataSource.decodeServerConfig(guid)?.let { Triple(it.remarks, it.server, it.serverPort) } == keep
        }
        if (match != null) dataSource.setSelectServer(match)
    }

    class Factory(private val app: Application, private val dataSource: MainDataSource) : ViewModelProvider.Factory {
        @Suppress("UNCHECKED_CAST")
        override fun <T : ViewModel> create(modelClass: Class<T>): T = HomeViewModel(app, dataSource) as T
    }

    private companion object {
        const val VERIFY_TIMEOUT_MS = 20_000L
        const val BULK_TIMEOUT_MS = 45_000L
        const val RAW_PING_TIMEOUT_MS = 3000
    }
}
