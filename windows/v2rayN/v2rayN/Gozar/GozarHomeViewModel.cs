using System.Net;
using System.Net.Http;
using System.Collections.Concurrent;
using System.Net.Sockets;
using ServiceLib.Services;
using System.Windows.Threading;
using ServiceLib.Gozar;

namespace v2rayN.Gozar;

public enum ConnState { Disconnected, Selecting, Connecting, Verifying, Connected, NoInternet, Disconnecting, Error }

public sealed record ServerOption(string Id, string Name)
{
    public string Type { get; init; } = "";
    public string Address { get; init; } = "";
    public int Port { get; init; }
    public string Transport { get; init; } = "";
    public string Tls { get; init; } = "";
    /// <summary>Behind TLS with a domain: the clean IP finder can make copies of it.</summary>
    public bool CanFindIp { get; init; }
    /// <summary>A copy gozar added with a clean IP.</summary>
    public bool IsCleanIp { get; init; }
}

/// <summary>
/// Customer-facing home logic. Drives the upstream engine (MainWindowViewModel for core reloads
/// and subscriptions, StatusBarViewModel for system proxy / TUN) without changing it.
/// </summary>
public sealed class GozarHomeViewModel : INotifyPropertyChanged
{
    private readonly MainWindowViewModel _main;
    private readonly Config _config = AppManager.Instance.Config;
    private readonly DispatcherTimer _qualityTimer;
    private CancellationTokenSource? _testCts;

    public GozarSettings Settings { get; } = GozarSettings.Load();

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised when a connect needs the one-time mode choice.</summary>
    public event Action? ModeChoiceRequested;

    /// <summary>Raised for short, user-facing notices (toast/snackbar).</summary>
    public event Action<string>? Notice;

    public NewsState News { get; } = NewsState.Load();

    /// <summary>Raised with the posts that were never notified before.</summary>
    public event Action<List<ChannelPost>>? NewPosts;

    /// <summary>A renewal reminder is due (title, body); the window shows it next to the clock.</summary>
    public event Action<string, string>? AccountAlert;

    private readonly DispatcherTimer _newsTimer = new() { Interval = TimeSpan.FromMinutes(15) };

    public GozarHomeViewModel(MainWindowViewModel main)
    {
        _main = main;
        _newsTimer.Tick += async (_, _) => { if (IsRunning) await SyncNewsAsync(); };
        _newsTimer.Start();
        _qualityTimer = new DispatcherTimer { Interval = AutoSelect.CheckInterval };
        _qualityTimer.Tick += async (_, _) => await CheckQualityAsync(force: false);
        _qualityTimer.Start();
    }

    // ---------- observable state ----------

    private ConnState _conn = ConnState.Disconnected;
    public ConnState Conn { get => _conn; private set => Set(ref _conn, value, nameof(Conn), nameof(IsRunning)); }

    private string? _errorText;
    public string? ErrorText { get => _errorText; private set => Set(ref _errorText, value); }

    private int? _realDelayMs;
    public int? RealDelayMs { get => _realDelayMs; private set => Set(ref _realDelayMs, value); }

    /// <summary>Last real-delay result per server (ms; -1 = failed). Shown in the table view.</summary>
    public IReadOnlyDictionary<string, int> ServerDelays { get => _serverDelays; private set => Set(ref _serverDelays, value); }
    private IReadOnlyDictionary<string, int> _serverDelays = new Dictionary<string, int>();

    public bool DelayTesting { get => _delayTesting; private set => Set(ref _delayTesting, value); }
    private bool _delayTesting;

    /// <summary>Tests every server of the subscription (the table's "test delays" button).</summary>
    public async Task TestDelaysAsync()
    {
        if (DelayTesting)
        {
            return;
        }
        DelayTesting = true;
        try
        {
            await RunRealPingAsync();
        }
        finally
        {
            DelayTesting = false;
        }
    }

    // ---------- clean IP finder ----------

    /// <summary>Tests random Cloudflare addresses from the user's own network with the server's SNI.</summary>
    public async Task<List<CleanIpFinder.Result>> FindCleanIpsAsync(string serverId, int count, Action<int, int, int> progress, CancellationToken ct)
    {
        var p = await AppManager.Instance.GetProfileItem(serverId);
        if (p is null || !CleanIpFinder.IsCandidateServer(p))
        {
            return [];
        }
        var ips = CleanIpFinder.Sample(CleanIpFinder.CloudflareIpv4, count, Random.Shared);
        if (Settings.CleanIpUseFofa)
        {
            var fofa = await CleanIpFinder.FetchFofaAsync(Settings.CleanIpCountry, 100, ct, Settings.CleanIpFofaKey);
            Logging.SaveLog($"CleanIp FOFA candidates: {fofa.Count}");
            // FOFA's addresses first (they are known to answer), then the random sample.
            ips = [.. fofa.Concat(ips).Distinct()];
        }
        int done = 0, ok = 0;
        return await CleanIpFinder.TestAsync(ips, p.Port, CleanIpFinder.SniOf(p), 16, TimeSpan.FromSeconds(3), r =>
        {
            var d = Interlocked.Increment(ref done);
            var o = r.TlsOk ? Interlocked.Increment(ref ok) : Volatile.Read(ref ok);
            progress(d, ips.Count, o);
        }, ct);
    }

    /// <summary>Adds copies of the server that connect to the given addresses; returns how many were added.</summary>
    public async Task<int> AddCleanIpServersAsync(string serverId, IReadOnlyList<CleanIpFinder.Result> picks)
    {
        var src = await AppManager.Instance.GetProfileItem(serverId);
        if (src is null)
        {
            return 0;
        }
        var baseName = (src.Remarks.IsNullOrEmpty() ? src.Address : src.Remarks).Trim();
        if (baseName.Length > 24)
        {
            baseName = baseName[..24];
        }
        var added = 0;
        foreach (var r in picks)
        {
            var clone = CleanIpFinder.CloneWithIp(src, r.Ip, $"{baseName} · IP {r.Ip}");
            if (await ConfigHandler.AddServerCommon(_config, clone) == 0)
            {
                Settings.CleanIpServerIds.Add(clone.IndexId);
                added++;
            }
        }
        Settings.Save();
        await ReloadAsync();
        return added;
    }

    public void SetCleanIpOptions(bool useFofa, string country)
    {
        Settings.CleanIpUseFofa = useFofa;
        var c = country.Trim().ToUpperInvariant();
        Settings.CleanIpCountry = c.Length == 2 && c.All(char.IsAsciiLetter) ? c : "IR";
        Settings.Save();
    }

    /// <summary>Saves the user's own FOFA key (empty clears it: the built-in key is used again).</summary>
    public bool SetFofaKey(string input)
    {
        var trimmed = input.Trim();
        var key = trimmed.Length == 0 ? null : CleanIpFinder.NormalizeFofaKey(trimmed);
        if (trimmed.Length > 0 && key is null)
        {
            return false;
        }
        Settings.CleanIpFofaKey = key;
        Settings.Save();
        return true;
    }

    public int CleanIpServerCount => Servers.Count(s => s.IsCleanIp);

    /// <summary>Removes every server gozar added with a clean IP.</summary>
    public async Task RemoveCleanIpServersAsync()
    {
        var items = new List<ProfileItem>();
        foreach (var id in Settings.CleanIpServerIds)
        {
            if (await AppManager.Instance.GetProfileItem(id) is { } p)
            {
                items.Add(p);
            }
        }
        if (items.Count > 0)
        {
            if (items.Any(i => i.IndexId == SelectedId) && Servers.FirstOrDefault(s => !s.IsCleanIp) is { } keep)
            {
                await SelectAsync(keep.Id, fromAuto: Settings.AutoSelect);
            }
            await ConfigHandler.RemoveServers(_config, items);
        }
        Settings.CleanIpServerIds.Clear();
        Settings.Save();
        await ReloadAsync();
    }

    public void SetServerTable(bool table)
    {
        Settings.ServerTable = table;
        Settings.Save();
        Raise(nameof(Settings));
    }

    private int? _rawPingMs;
    public int? RawPingMs { get => _rawPingMs; private set => Set(ref _rawPingMs, value); }

    private SubItem? _primary;
    public SubItem? Primary { get => _primary; private set => Set(ref _primary, value); }

    private SubscriptionMeta? _meta;
    public SubscriptionMeta? Meta { get => _meta; private set => Set(ref _meta, value); }

    private IReadOnlyList<ServerOption> _servers = [];
    public IReadOnlyList<ServerOption> Servers { get => _servers; private set => Set(ref _servers, value); }

    private string? _selectedId;
    public string? SelectedId { get => _selectedId; private set => Set(ref _selectedId, value, nameof(SelectedId), nameof(SelectedName)); }

    public string? SelectedName => Servers.FirstOrDefault(s => s.Id == SelectedId)?.Name;

    private int _otherSubs;
    public int OtherSubs { get => _otherSubs; private set => Set(ref _otherSubs, value); }

    private bool _loaded;
    public bool Loaded { get => _loaded; private set => Set(ref _loaded, value); }

    private bool _busy;
    public bool Busy { get => _busy; private set => Set(ref _busy, value); }

    public bool IsRunning => Conn is ConnState.Connected or ConnState.Verifying or ConnState.NoInternet;

    // ---------- data ----------

    private bool _routingApplied;

    /// <summary>Applies the Iran-direct / all-through-server routing choice and reloads the core.</summary>
    public async Task SetIranDirectAsync(bool enabled)
    {
        Settings.IranDirect = enabled;
        Settings.Save();
        await GozarRouting.ApplyAsync(_config, enabled);
        await _main.Reload();
        if (IsRunning)
        {
            await VerifyAsync();
        }
    }

    public async Task ReloadAsync()
    {
        if (!_routingApplied)
        {
            _routingApplied = true;
            RepairLeftoverProxy();
            if (Settings.TelegramHelper)
            {
                SetTelegramHelper(true);
            }
            try
            {
                await GozarRouting.ApplyAsync(_config, Settings.IranDirect);
            }
            catch (Exception ex)
            {
                // Never let routing setup stop the window from loading; it is applied again on the next change.
                Logging.SaveLog("GozarRouting", ex);
            }
        }
        var subs = (await AppManager.Instance.SubItems())?.Where(s => s.Url.IsNotEmpty()).ToList() ?? [];
        var current = _config.IndexId.IsNotEmpty() ? await AppManager.Instance.GetProfileItem(_config.IndexId) : null;
        var primary = subs.FirstOrDefault(s => s.Id == current?.Subid) ?? subs.FirstOrDefault();
        var servers = primary is null
            ? []
            : (await AppManager.Instance.ProfileItems(primary.Id) ?? [])
                .Select(p => new ServerOption(p.IndexId, Ltr(p.Remarks.IsNullOrEmpty() ? p.Address : p.Remarks))
                {
                    Type = p.ConfigType.ToString().ToUpperInvariant(),
                    Address = p.Address ?? "",
                    Port = p.Port,
                    Transport = p.Network ?? "",
                    Tls = p.StreamSecurity ?? "",
                    CanFindIp = CleanIpFinder.IsCandidateServer(p),
                    IsCleanIp = Settings.CleanIpServerIds.Contains(p.IndexId),
                }).ToList();

        Primary = primary;
        Meta = primary is null ? null : SubscriptionMetaStore.Get(primary.Id);
        CheckAccountAlerts(subs.Select(s => s.Id));
        Servers = servers;
        OtherSubs = Math.Max(0, subs.Count - 1);
        SelectedId = servers.Any(s => s.Id == current?.IndexId) ? current!.IndexId : servers.FirstOrDefault()?.Id;
        if (SelectedId is not null && SelectedId != _config.IndexId)
        {
            await _main.ProfilesViewModel.SetDefaultServer(SelectedId);
        }
        Loaded = true;

        // Reflect a connection that was left on (system proxy or TUN) when gozar last ran.
        if (!IsRunning && Conn is ConnState.Disconnected && EngineConnected())
        {
            await VerifyAsync();
        }
    }

    /// <summary>Server names are Latin; keep brackets and slashes in order inside RTL layout.</summary>
    private static string Ltr(string text) => "‎" + text + "‎";

    private bool EngineConnected() =>
        _config.TunModeItem.EnableTun || _config.SystemProxyItem.SysProxyType == ESysProxyType.ForcedChange;

    // ---------- connect / disconnect ----------

    public async Task ToggleAsync()
    {
        if (IsRunning || Conn == ConnState.Error && EngineConnected())
        {
            await DisconnectAsync();
        }
        else if (Conn is ConnState.Disconnected or ConnState.Error)
        {
            await ConnectAsync();
        }
    }

    public async Task ConnectAsync()
    {
        if (Settings.ConnectMode is null)
        {
            // Owner decision: TUN (all apps, with the kill switch) is the default; System Proxy stays selectable.
            Settings.ConnectMode = GozarConnectMode.Tun;
            Settings.Save();
        }
        ErrorText = null;
        if (Settings.AutoSelect)
        {
            Conn = ConnState.Selecting;
            var best = await PickBestAsync();
            if (best is null)
            {
                ErrorText = T.Get("auto.none");
                Conn = ConnState.Error;
                return;
            }
            await SelectAsync(best, fromAuto: true);
        }
        if (SelectedId is null)
        {
            Conn = ConnState.Disconnected;
            return;
        }

        Conn = ConnState.Connecting;
        if (Settings.ConnectMode == GozarConnectMode.Tun)
        {
            if (!Utils.IsAdministrator())
            {
                Settings.ConnectAfterElevation = true;
                Settings.Save();
                Notice?.Invoke(T.Get("mode.tun.elevate"));
                await AppManager.Instance.RebootAsAdmin();
                return;
            }
            RestoreUserProxy();
            StatusBarViewModel.Instance.EnableTun = true;
            // The block needs the TUN adapter to exist, so it follows the tunnel start. Before this moment
            // traffic was direct anyway; from here on, a dropped tunnel or a crash leaks nothing.
            await ApplyKillSwitchAsync();
        }
        else
        {
            StatusBarViewModel.Instance.EnableTun = false;
            // The kill switch belongs to TUN mode only; never leave its block behind in System Proxy mode.
            await ReleaseKillSwitchAsync();
            StatusBarViewModel.Instance.SystemProxySelected = (int)ESysProxyType.ForcedChange;
        }
        await VerifyAsync();
    }

    public async Task DisconnectAsync()
    {
        // Disconnecting on purpose means "stay disconnected", also after a restart.
        Settings.ReconnectOnStart = false;
        Settings.Save();
        _testCts?.Cancel();
        Conn = ConnState.Disconnecting;
        StatusBarViewModel.Instance.EnableTun = false;
        RestoreUserProxy();
        await ReleaseKillSwitchAsync();
        await Task.Delay(300);
        RealDelayMs = null;
        Conn = ConnState.Disconnected;
    }

    // ---------- kill switch ----------

    /// <summary>True while Windows Firewall blocks all traffic outside gozar's tunnel.</summary>
    public bool KillSwitchEngaged => Settings.KillSwitchEngaged;

    public void SetKillSwitch(bool on)
    {
        Settings.KillSwitch = on;
        Settings.Save();
        if (!on)
        {
            _ = ReleaseKillSwitchAsync();
        }
        else if (IsRunning && Settings.ConnectMode == GozarConnectMode.Tun)
        {
            _ = ApplyKillSwitchAsync();
        }
    }

    private async Task ApplyKillSwitchAsync()
    {
        if (!Settings.KillSwitch)
        {
            return;
        }
        var result = await KillSwitch.EngageAsync(Settings, KillSwitch.OwnPrograms());
        switch (result)
        {
            case KillSwitch.Result.FirewallOff:
                Notice?.Invoke(T.Get("kill.firewallOff"));
                break;
            case KillSwitch.Result.Failed:
            case KillSwitch.Result.NotAdmin:
                Notice?.Invoke(T.Get("kill.failed"));
                Logging.SaveLog($"KillSwitch engage: {result}");
                break;
        }
        Raise(nameof(KillSwitchEngaged));
    }

    /// <summary>Removes the block (user disconnected, left TUN mode, turned the switch off, or exits).</summary>
    public async Task ReleaseKillSwitchAsync()
    {
        if (!Settings.KillSwitchEngaged && Settings.KillSwitchSaved == null)
        {
            return;
        }
        var result = await KillSwitch.ReleaseAsync(Settings);
        if (result == KillSwitch.Result.NotAdmin)
        {
            // Left over from a crash while gozar now runs without admin rights: ask to elevate once.
            Notice?.Invoke(T.Get("kill.needAdmin"));
        }
        Raise(nameof(KillSwitchEngaged));
    }

    /// <summary>"Restore internet" after a crash left the block in place (elevates when needed).</summary>
    public async Task RestoreInternetAsync()
    {
        if (Utils.IsAdministrator())
        {
            await ReleaseKillSwitchAsync();
            return;
        }
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Utils.GetExePath(), KillSwitch.ReleaseArg) { UseShellExecute = true, Verb = "runas" })?.WaitForExit(60_000);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return; // the user declined the UAC prompt
        }
        var fresh = GozarSettings.Reread();
        Settings.KillSwitchEngaged = fresh.KillSwitchEngaged;
        Settings.KillSwitchSaved = fresh.KillSwitchSaved;
        Raise(nameof(KillSwitchEngaged));
    }

    /// <summary>
    /// Leaves the Windows proxy as the user had it before gozar: the engine stops managing it
    /// (Unchanged) and the captured settings are written back. Without a snapshot, gozar's own
    /// proxy entry is cleared only if it is still set.
    /// </summary>
    private void RestoreUserProxy()
    {
        var wasOurs = _config.SystemProxyItem.SysProxyType is ESysProxyType.ForcedChange or ESysProxyType.Pac;
        StatusBarViewModel.Instance.SystemProxySelected = (int)ESysProxyType.Unchanged;
        if (!wasOurs)
        {
            return;
        }
        if (!ProxySnapshot.RestoreRemembered())
        {
            ServiceLib.Handler.SysProxy.ProxySettingWindows.UnsetProxy();
        }
    }

    /// <summary>
    /// If gozar was killed while its system proxy was on (no chance to restore), Windows still points
    /// at gozar's port. When gozar is not supposed to be the proxy now, put back the user's settings.
    /// </summary>
    private void RepairLeftoverProxy()
    {
        if (_config.SystemProxyItem.SysProxyType is ESysProxyType.ForcedChange or ESysProxyType.Pac)
        {
            return; // gozar is meant to be connected; the engine re-applies its proxy
        }
        var now = ProxySnapshot.Capture(LocalPort);
        var pointsAtUs = now.Server is null && Microsoft.Win32.Registry.CurrentUser
            .OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings")?.GetValue("ProxyServer") is string raw
            && ProxySnapshot.IsSelf(raw, LocalPort);
        if (!pointsAtUs)
        {
            return;
        }
        (Settings.SavedProxy ?? new ProxySnapshot(false, null, null, null)).Restore();
        Settings.SavedProxy = null;
        Settings.Save();
    }

    /// <summary>Called once at startup: finishes a TUN connect that required an elevation restart.</summary>
    public async Task ResumeAfterElevationAsync()
    {
        // Was connected before Windows restarted (or gozar was closed by the system): connect again.
        // The kill switch block has stayed in place meanwhile, so nothing went out unprotected.
        if (!Settings.ConnectAfterElevation && Settings.ReconnectOnStart && !IsRunning && SelectedId is not null)
        {
            await ConnectAsync();
            return;
        }
        if (!Settings.ConnectAfterElevation)
        {
            return;
        }
        Settings.ConnectAfterElevation = false;
        Settings.Save();
        if (Utils.IsAdministrator())
        {
            await ConnectAsync();
        }
    }

    public async Task SetModeAsync(GozarConnectMode mode, bool connect)
    {
        var changed = Settings.ConnectMode != mode;
        Settings.ConnectMode = mode;
        Settings.Save();
        if (mode != GozarConnectMode.Tun)
        {
            await ReleaseKillSwitchAsync();
        }
        if (connect)
        {
            await ConnectAsync();
        }
        else if (changed && IsRunning)
        {
            await DisconnectAsync();
            await ConnectAsync();
        }
    }

    /// <summary>
    /// Real check through the core's local proxy (HTTP probe), plus a raw TCP ping to the server.
    /// The core restarts after a mode change, so the probe is retried a few times.
    /// </summary>
    public async Task VerifyAsync()
    {
        // TUN can also be brought up by the engine itself (e.g. restored at startup after a reboot),
        // not only by ConnectAsync: whenever TUN is up, (re)apply the kill switch so its tunnel permit
        // follows the current TUN adapter (replaced atomically, no gap).
        if (Settings.ConnectMode == GozarConnectMode.Tun && Settings.KillSwitch
            && _config.TunModeItem.EnableTun && Utils.IsAdministrator())
        {
            await ApplyKillSwitchAsync();
        }
        Conn = ConnState.Verifying;
        var raw = MeasureRawPingAsync();
        var delay = -1;
        for (var attempt = 0; attempt < 3 && delay <= 0; attempt++)
        {
            await Task.Delay(attempt == 0 ? 1200 : 1500);
            if (!EngineConnected())
            {
                Conn = ConnState.Disconnected;
                return;
            }
            delay = (await Task.Run(ConnectionHandler.RunAvailabilityCheck)).Time;
        }
        await raw;
        RealDelayMs = delay > 0 ? delay : null;
        Conn = delay > 0 ? ConnState.Connected : ConnState.NoInternet;
        if (delay > 0)
        {
            if (!Settings.ReconnectOnStart)
            {
                Settings.ReconnectOnStart = true; // connected: after a restart gozar connects again by itself
                Settings.Save();
            }
            AutoStopTelegramHelper("tg.auto.vpn");
            _ = SyncNewsAsync();
        }
    }

    /// <summary>
    /// TCP connect time to the selected server. In TUN mode our own sockets may be captured
    /// by the tunnel, so the value is only refreshed while TUN is off.
    /// </summary>
    private async Task MeasureRawPingAsync()
    {
        if (_config.TunModeItem.EnableTun || SelectedId is null)
        {
            return;
        }
        var p = await AppManager.Instance.GetProfileItem(SelectedId);
        if (p is null || p.Address.IsNullOrEmpty())
        {
            return;
        }
        try
        {
            using var client = new TcpClient();
            var sw = Stopwatch.StartNew();
            using var cts = new CancellationTokenSource(3000);
            await client.ConnectAsync(p.Address, p.Port, cts.Token);
            RawPingMs = (int)sw.ElapsedMilliseconds;
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException)
        {
            RawPingMs = null;
        }
    }

    // ---------- channel news ----------

    /// <summary>
    /// Fetches the channel through gozar's own local proxy (t.me is filtered in Iran); only while
    /// connected, on each connect and every 15 minutes. Failures never affect the connection.
    /// </summary>
    public async Task SyncNewsAsync()
    {
        try
        {
            var handler = new HttpClientHandler { Proxy = new WebProxy($"http://{LocalEndpoint}"), UseProxy = true };
            using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(25) };
            http.DefaultRequestHeaders.UserAgent.TryParseAdd(Utils.GetVersion(false));
            var html = await http.GetStringAsync(ChannelFeed.Url);
            var fresh = ChannelFeed.Parse(html);
            var newOnes = News.Replace(fresh, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            News.Save();
            Raise(nameof(News));
            if (newOnes.Count > 0)
            {
                NewPosts?.Invoke(newOnes);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            Logging.SaveLog($"News sync failed: {ex.GetType().Name}");
        }
    }

    public void MarkNewsRead()
    {
        News.MarkAllRead();
        News.Save();
        Raise(nameof(News));
    }

    // ---------- Telegram helper route ----------

    private TgWsProxy? _tg;

    public bool TelegramHelperOn => _tg?.Running == true;

    public string TelegramLink => TgWsProxy.TelegramLink(Settings.TelegramPort, TelegramSecret());

    private byte[] TelegramSecret()
    {
        if (Settings.TelegramSecret is not { Length: 32 })
        {
            Settings.TelegramSecret = Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16));
            Settings.Save();
        }
        return Convert.FromHexString(Settings.TelegramSecret);
    }

    /// <summary>Owner decision: the helper stays on until the VPN connects, then turns itself off and says why.</summary>
    private void AutoStopTelegramHelper(string reasonKey)
    {
        if (_tg is null)
        {
            return;
        }
        SetTelegramHelper(false);
        Notice?.Invoke(T.Get(reasonKey));
        Gozar.GozarShell.ShowTrayNotification?.Invoke(T.Get("tg.auto.title"), T.Get(reasonKey));
    }

    /// <summary>Shows each due renewal reminder once (3 days left, 90% used, or run out).</summary>
    public void CheckAccountAlerts(IEnumerable<string> subIds)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        foreach (var id in subIds)
        {
            var sent = Settings.AlertsSent.GetValueOrDefault(id) ?? [];
            if (AccountAlerts.Due(SubscriptionMetaStore.Get(id), now, sent) is not { } alert)
            {
                continue;
            }
            var (title, body) = alert.Kind switch
            {
                AccountAlerts.Kind.ExpiresSoon => (T.Get("alert.expiring"), T.F("alert.expiring.body", alert.DaysLeft)),
                AccountAlerts.Kind.Expired => (T.Get("alert.expired"), T.Get("alert.expired.body")),
                AccountAlerts.Kind.QuotaLow => (T.Get("alert.quotaLow"), T.F("alert.quotaLow.body", alert.PercentUsed)),
                _ => (T.Get("alert.quotaUsed"), T.Get("alert.quotaUsed.body")),
            };
            AccountAlert?.Invoke(title, body);
            Settings.AlertsSent[id] = [.. sent, alert.Key];
            Settings.Save();
        }
    }

    /// <summary>
    /// Saves the user's own Cloudflare Worker (empty removes it). The built-in Worker is always tried
    /// first. Returns false when the address is not valid. A running helper restarts to use it.
    /// </summary>
    public bool SetCustomWorker(string input)
    {
        var trimmed = input.Trim();
        var normalized = trimmed.Length == 0 ? "" : GozarSettings.NormalizeWorker(trimmed);
        if (normalized is null)
        {
            return false;
        }
        Settings.TelegramWorkers = normalized.Length == 0 ? [] : [normalized];
        Settings.Save();
        if (_tg is not null)
        {
            SetTelegramHelper(false);
            SetTelegramHelper(true);
        }
        return true;
    }

    /// <summary>Starts/stops the local Telegram-only proxy. Independent of the VPN connection.</summary>
    public bool SetTelegramHelper(bool on)
    {
        _tg?.Stop();
        _tg = null;
        if (on)
        {
            if (!LocalPortRules.IsFree(Settings.TelegramPort))
            {
                Notice?.Invoke(T.F("port.busy", Settings.TelegramPort));
                on = false;
            }
            else
            {
                _tg = new TgWsProxy(TelegramSecret(), Settings.TelegramPort, Settings.AllTelegramWorkers());
                _tg.Start();
            }
        }
        Settings.TelegramHelper = on;
        Settings.Save();
        Raise(nameof(TelegramHelperOn));
        return on;
    }

    // ---------- local proxy port ----------

    public int LocalPort => AppManager.Instance.GetLocalPort(EInboundProtocol.socks);

    public string LocalEndpoint => $"{Global.Loopback}:{LocalPort}";

    /// <summary>
    /// Changes the local mixed (SOCKS/HTTP) port. Rejected unless it is a free, unprivileged port.
    /// The core restarts on the new port and, if gozar's system proxy is on, Windows is updated too.
    /// </summary>
    public async Task<bool> ChangePortAsync(int port)
    {
        if (!LocalPortRules.IsAllowed(port))
        {
            Notice?.Invoke(T.Get("port.invalid"));
            return false;
        }
        if (port == LocalPort)
        {
            return true;
        }
        if (!LocalPortRules.IsFree(port))
        {
            Notice?.Invoke(T.F("port.busy", port));
            return false;
        }
        _config.Inbound.First().LocalPort = port;
        await ConfigHandler.SaveConfig(_config);
        await _main.Reload();
        if (_config.SystemProxyItem.SysProxyType == ESysProxyType.ForcedChange)
        {
            await ServiceLib.Handler.SysProxy.SysProxyHandler.UpdateSysProxy(_config, false);
        }
        Raise(nameof(LocalEndpoint));
        Notice?.Invoke(T.F("port.saved", LocalEndpoint));
        if (IsRunning)
        {
            await VerifyAsync();
        }
        return true;
    }

    // ---------- servers ----------

    public async Task SelectAsync(string id, bool fromAuto = false)
    {
        if (!fromAuto && Settings.AutoSelect)
        {
            SetAutoSelect(false);
        }
        if (id == SelectedId && id == _config.IndexId)
        {
            return;
        }
        SelectedId = id;
        await _main.ProfilesViewModel.SetDefaultServer(id);
        if (IsRunning)
        {
            await VerifyAsync();
        }
    }

    public void SetAutoSelect(bool enabled)
    {
        Settings.AutoSelect = enabled;
        Settings.Save();
        Raise(nameof(Settings));
        if (enabled && IsRunning)
        {
            _ = CheckQualityAsync(force: true);
        }
    }

    private async Task<string?> PickBestAsync()
    {
        var results = await RunRealPingAsync();
        return results is null ? null : AutoSelect.Best(results, Servers.Select(s => s.Id));
    }

    /// <summary>Real-delay test of every server of the primary subscription via a separate test core.</summary>
    private async Task<Dictionary<string, int>?> RunRealPingAsync()
    {
        if (Primary is null || Servers.Count == 0)
        {
            return null;
        }
        _testCts?.Cancel();
        _testCts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var results = new ConcurrentDictionary<string, int>();
        var profiles = await AppManager.Instance.ProfileItems(Primary.Id) ?? [];
        var service = new SpeedtestService(_config, r =>
        {
            if (r.IndexId is not null && AutoSelect.ParseDelay(r.Delay) is { } d)
            {
                results[r.IndexId] = d;
            }
            return Task.CompletedTask;
        });
        try
        {
            await service.RunLoop(ESpeedActionType.Realping, profiles, _testCts.Token);
        }
        catch (OperationCanceledException)
        {
            // Use whatever finished before the deadline.
        }
        var all = Servers.ToDictionary(s => s.Id, s => results.TryGetValue(s.Id, out var d) ? d : -1);
        ServerDelays = all;
        return new Dictionary<string, int>(results);
    }

    private async Task CheckQualityAsync(bool force)
    {
        if (!Settings.AutoSelect || Conn is not (ConnState.Connected or ConnState.NoInternet))
        {
            Logging.SaveLog($"AutoSelect check skipped: auto={Settings.AutoSelect} state={Conn}");
            return;
        }
        await VerifyAsync();
        var current = RealDelayMs;
        var results = await RunRealPingAsync();
        if (results is null)
        {
            Logging.SaveLog("AutoSelect check: no test results");
            return;
        }
        var best = AutoSelect.Best(results, Servers.Select(s => s.Id));
        var now = DateTimeOffset.UtcNow;
        var sw = AutoSelect.ShouldSwitch(SelectedId, current, best, best is null ? null : results[best], Settings.LastAutoSwitchAt, now);
        Logging.SaveLog($"AutoSelect check: current={current?.ToString() ?? "failed"} ok={results.Count}/{Servers.Count} best={(best is null ? "-" : results[best].ToString())} switch={sw}");
        if (sw)
        {
            Settings.LastAutoSwitchAt = now;
            Settings.Save();
            await SelectAsync(best!, fromAuto: true);
            Notice?.Invoke(T.F("auto.switched", SelectedName ?? ""));
        }
    }

    // ---------- subscriptions ----------

    public async Task<bool> RefreshAsync()
    {
        if (Primary is null || Busy)
        {
            return false;
        }
        Busy = true;
        try
        {
            var before = SubscriptionMetaStore.Get(Primary.Id)?.FetchedAtMs ?? 0;
            await _main.UpdateSubscriptionProcess(Primary.Id, false);
            var ok = (SubscriptionMetaStore.Get(Primary.Id)?.FetchedAtMs ?? 0) > before;
            await ReloadAsync();
            Notice?.Invoke(T.Get(ok ? "sub.refreshOk" : "sub.refreshFailed"));
            return ok;
        }
        finally
        {
            Busy = false;
        }
    }

    /// <summary>Adds a subscription only if its first fetch yields servers; otherwise nothing is kept.</summary>
    public async Task<bool> AddAsync(string rawUrl)
    {
        var url = rawUrl.Trim();
        if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || Utils.TryUri(url) is null)
        {
            Notice?.Invoke(T.Get("add.invalid"));
            return false;
        }
        var subs = await AppManager.Instance.SubItems() ?? [];
        if (subs.Any(s => s.Url == url))
        {
            Notice?.Invoke(T.Get("add.exists"));
            return false;
        }
        Busy = true;
        try
        {
            if (await ConfigHandler.AddSubItem(_config, url) != 0)
            {
                Notice?.Invoke(T.Get("add.failed"));
                return false;
            }
            var sub = (await AppManager.Instance.SubItems())?.FirstOrDefault(s => s.Url == url);
            if (sub is null)
            {
                return false;
            }
            await _main.UpdateSubscriptionProcess(sub.Id, false);
            var count = (await AppManager.Instance.ProfileItems(sub.Id))?.Count ?? 0;
            if (count == 0)
            {
                await ConfigHandler.DeleteSubItem(_config, sub.Id);
                SubscriptionMetaStore.Remove(sub.Id);
                Notice?.Invoke(T.Get("add.failed"));
                await ReloadAsync();
                return false;
            }
            if (SelectedId is null)
            {
                var first = (await AppManager.Instance.ProfileItems(sub.Id))!.First().IndexId;
                await _main.ProfilesViewModel.SetDefaultServer(first);
            }
            await ReloadAsync();
            Notice?.Invoke(T.F("add.ok", count));
            return true;
        }
        finally
        {
            Busy = false;
        }
    }

    // ---------- plumbing ----------

    private void Set<TV>(ref TV field, TV value, [System.Runtime.CompilerServices.CallerMemberName] string name = "", string? also = null)
    {
        if (EqualityComparer<TV>.Default.Equals(field, value))
        {
            return;
        }
        field = value;
        Raise(name);
        if (also is not null)
        {
            Raise(also);
        }
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
