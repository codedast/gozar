using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Globalization;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ServiceLib.Gozar;

namespace v2rayN.Gozar;

/// <summary>gozar's customer-facing main window. The upstream window stays available as "advanced".</summary>
public partial class GozarHomeWindow
{
    private readonly GozarHomeViewModel _vm;
    private readonly Action _openAdvanced;
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(4) };
    private bool _renderingServers;
    private int _guideIndex;

    public GozarHomeWindow(GozarHomeViewModel vm, Action openAdvanced)
    {
        InitializeComponent();
        _vm = vm;
        _openAdvanced = openAdvanced;
        GozarTheme.Apply(vm.Settings.Theme);
        FlowDirection = T.IsFa ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Resources/v2rayN.ico"));

        _vm.PropertyChanged += (_, _) => Dispatcher.Invoke(Render);
        _vm.Notice += msg => Dispatcher.Invoke(() => ShowToast(msg));
        _vm.ModeChoiceRequested += () => Dispatcher.Invoke(ShowModeChoice);
        _toastTimer.Tick += (_, _) => { toast.Visibility = Visibility.Collapsed; _toastTimer.Stop(); };

        btnConnect.Click += async (_, _) => await _vm.ToggleAsync();
        btnRecheck.Click += async (_, _) => await _vm.VerifyAsync();
        btnRefresh.Click += async (_, _) => await _vm.RefreshAsync();
        btnBuy.Click += (_, _) => TgLink.Open(TgLink.Bot);
        btnAdd.Click += (_, _) => ShowAdd();
        btnEmptyAdd.Click += (_, _) => ShowAdd();
        btnSupport.Click += (_, _) => ShowSupport();
        btnNews.Click += (_, _) => ShowNews();
        btnHelper.Click += (_, _) => ShowTelegramHelper();
        btnRestoreNet.Click += async (_, _) => await _vm.RestoreInternetAsync();
        _vm.NewPosts += posts => Dispatcher.Invoke(() => NotifyNews(posts));
        // Renewal reminders: tray notification (clicking it opens gozar) plus a toast in the window.
        _vm.AccountAlert += (title, body) => Dispatcher.Invoke(() =>
        {
            GozarShell.ShowTrayNotification?.Invoke(title, body + " " + T.Get("alert.renewHint"));
            ShowToast(title);
        });
        var alertTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromHours(6) };
        alertTimer.Tick += async (_, _) => await _vm.ReloadAsync();
        alertTimer.Start();
        btnSettings.Click += (_, _) => ShowSettings();
        btnPort.Click += (_, _) => ShowPort();
        rbProxy.Checked += async (_, _) => { if (!_renderingServers) await _vm.SetModeAsync(GozarConnectMode.SystemProxy, false); };
        rbTun.Checked += async (_, _) => { if (!_renderingServers) await _vm.SetModeAsync(GozarConnectMode.Tun, false); };
        cmbServer.SelectionChanged += async (_, _) => await OnServerPicked();
        btnViewSimple.Click += (_, _) => _vm.SetServerTable(false);
        btnViewTable.Click += (_, _) => _vm.SetServerTable(true);
        btnTestDelays.Click += async (_, _) => await _vm.TestDelaysAsync();
        btnFindIp.Click += (_, _) => ShowCleanIp();
        btnRemoveCleanIps.Click += async (_, _) => { await _vm.RemoveCleanIpServersAsync(); ShowToast(T.Get("cleanip.removed")); };
        Toggled(chkAuto, () => { if (!_renderingServers) { _vm.SetAutoSelect(chkAuto.IsChecked == true); Render(); } });
        gridServers.SelectionChanged += async (_, _) =>
        {
            if (!_renderingServers && gridServers.SelectedItem is ServerRow row && row.Id != _vm.SelectedId)
            {
                await _vm.SelectAsync(row.Id);
            }
        };
        overlay.MouseLeftButtonDown += (s, e) => { if (e.OriginalSource == overlay) CloseOverlay(); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && overlay.Visibility == Visibility.Visible) CloseOverlay(); };
        splash.MouseLeftButtonDown += (_, _) => splash.Visibility = Visibility.Collapsed;

        Closing += (_, e) =>
        {
            // Closing keeps gozar in the tray, like the upstream window; exit is in the tray menu and settings.
            e.Cancel = true;
            Hide();
        };
        Loaded += async (_, _) =>
        {
            ApplyTexts();
            PlaySplash();
            try
            {
                await _vm.ReloadAsync();
            }
            finally
            {
                Render(); // always draw the window, even if loading data failed
            }
            await _vm.ResumeAfterElevationAsync();
            if (!_vm.Settings.GuideSeen)
            {
                await Task.Delay(1900);
                ShowGuide();
            }
        };
    }

    public bool IsConnected => _vm.IsRunning;

    public Task ToggleConnectionAsync() => _vm.ToggleAsync();

    public void ShowHide(bool show)
    {
        if (show)
        {
            Show();
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Activate();
        }
        else
        {
            Hide();
        }
    }

    // ---------- rendering ----------

    private void ApplyTexts()
    {
        btnSupport.Content = T.Get("support");
        btnSettings.Content = T.Get("settings");
        btnRecheck.Content = T.Get("action.recheck");
        btnRefresh.Content = T.Get("sub.refresh");
        btnRefresh.ToolTip = T.Get("sub.refresh");
        btnBuy.Content = T.Get("buy");
        btnAdd.Content = T.Get("add.title");
        btnEmptyAdd.Content = T.Get("add.title");
        txtEmptyTitle.Text = T.Get("empty.title");
        txtEmptyBody.Text = T.Get("empty.body");
        lblServer.Text = T.Get("server");
        btnViewSimple.Content = T.Get("view.simple");
        btnViewTable.Content = T.Get("view.table");
        chkAuto.Content = T.Get("auto");
        chkAuto.ToolTip = T.Get("auto.desc");
        rbProxy.Content = T.Get("mode.proxy");
        rbProxy.ToolTip = T.Get("mode.proxy.desc");
        rbTun.Content = T.Get("mode.tun");
        rbTun.ToolTip = T.Get("mode.tun.desc");
        btnPort.Content = T.Get("port.change");
        btnRestoreNet.Content = T.Get("kill.restore");
    }

    private void Render()
    {
        var empty = _vm.Loaded && _vm.Primary is null;
        panelEmpty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        panelMain.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;

        var conn = _vm.Conn;
        var brand = (Brush)FindResource("Gz.Brand");
        var warn = conn is ConnState.NoInternet or ConnState.Error;
        btnConnect.Background = conn == ConnState.Connected ? brand : warn ? (Brush)FindResource("Gz.Warn") : (Brush)FindResource("Gz.Surface");
        btnConnect.BorderBrush = conn == ConnState.Connected ? brand : (Brush)FindResource("Gz.Outline");
        GzMarkTint(conn == ConnState.Connected || warn);
        spinner.Visibility = conn is ConnState.Selecting or ConnState.Connecting or ConnState.Verifying or ConnState.Disconnecting
            ? Visibility.Visible : Visibility.Collapsed;
        btnConnect.IsEnabled = _vm.SelectedId is not null && conn is not (ConnState.Selecting or ConnState.Disconnecting);
        var actionName = T.Get(_vm.IsRunning ? "action.disconnect" : "action.connect");
        AutomationProperties.SetName(btnConnect, actionName);
        btnConnect.ToolTip = actionName;

        txtStatus.Text = conn switch
        {
            ConnState.Disconnected => T.Get("status.disconnected"),
            ConnState.Selecting => T.Get("status.selecting"),
            ConnState.Connecting => T.Get("status.connecting"),
            ConnState.Verifying => T.Get("status.verifying"),
            ConnState.Connected => T.Get("status.connected"),
            ConnState.NoInternet => T.Get("status.noInternet"),
            ConnState.Disconnecting => T.Get("status.disconnecting"),
            _ => _vm.ErrorText ?? T.Get("status.error"),
        };
        txtStatus.Foreground = conn switch
        {
            ConnState.Connected => brand,
            ConnState.NoInternet => (Brush)FindResource("Gz.Warn"),
            ConnState.Error => (Brush)FindResource("Gz.Error"),
            _ => (Brush)FindResource("Gz.OnSurface"),
        };
        var showDelays = conn is ConnState.Connected or ConnState.NoInternet;
        txtDelays.Visibility = btnRecheck.Visibility = showDelays ? Visibility.Visible : Visibility.Collapsed;
        var parts = new List<string>();
        if (_vm.RealDelayMs is { } real)
        {
            parts.Add(T.F("delay.real", Num(real)));
        }
        parts.Add(_vm.RawPingMs is { } raw ? T.F("delay.raw", Num(raw)) : T.Get("delay.rawUnknown"));
        txtDelays.Text = string.Join("  ·  ", parts);

        _renderingServers = true;
        rbProxy.IsChecked = (_vm.Settings.ConnectMode ?? GozarConnectMode.Tun) == GozarConnectMode.SystemProxy;
        rbTun.IsChecked = (_vm.Settings.ConnectMode ?? GozarConnectMode.Tun) == GozarConnectMode.Tun;
        var items = new List<ComboBoxItem>
        {
            new() { Content = T.Get("auto"), Tag = "auto", ToolTip = T.Get("auto.desc") },
        };
        items.AddRange(_vm.Servers.Select(s => new ComboBoxItem { Content = s.Name, Tag = s.Id, FlowDirection = FlowDirection.LeftToRight }));
        cmbServer.ItemsSource = items;
        cmbServer.SelectedItem = _vm.Settings.AutoSelect ? items[0] : items.FirstOrDefault(i => (string)i.Tag == _vm.SelectedId);
        RenderTable();
        _renderingServers = false;
        txtAutoNote.Text = _vm.Settings.AutoSelect && _vm.SelectedName is not null
            ? T.F("auto.current", _vm.SelectedName) + "\n" + T.Get("auto.note")
            : "";
        txtAutoNote.Visibility = txtAutoNote.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        // Local proxy endpoint, shown for System Proxy mode (apps can also be pointed at it manually).
        txtPort.Text = T.F("port.label", _vm.LocalEndpoint);
        panelPort.Visibility = (_vm.Settings.ConnectMode ?? GozarConnectMode.Tun) == GozarConnectMode.Tun ? Visibility.Collapsed : Visibility.Visible;

        var unread = _vm.News.Unread;
        btnNews.Content = unread > 0 ? $"{T.Get("news.title")} ({Num(unread)})" : T.Get("news.title");
        // Owner decision: the Telegram helper route has its own button, next to messages.
        btnHelper.Content = _vm.TelegramHelperOn ? "● " + T.Get("tg.title") : T.Get("tg.title");

        // Kill switch still blocking while not connected (e.g. after a crash): say so and offer a way out.
        var killBlocking = _vm.KillSwitchEngaged && !_vm.IsRunning && conn is not (ConnState.Connecting or ConnState.Selecting or ConnState.Verifying);
        txtKill.Text = killBlocking ? T.Get("kill.blocking") : _vm.KillSwitchEngaged && conn == ConnState.Connected ? T.Get("kill.active") : "";
        txtKill.Visibility = txtKill.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        btnRestoreNet.Visibility = killBlocking ? Visibility.Visible : Visibility.Collapsed;

        RenderSubscription();
        btnRefresh.IsEnabled = btnAdd.IsEnabled = !_vm.Busy;
    }

    private void GzMarkTint(bool onBrand)
    {
        // The mark uses Gz.Brand; on a filled button we override it locally with the on-brand colour.
        imgMark.Resources["Gz.Brand"] = onBrand ? FindResource("Gz.OnBrand") : FindResource("Gz.Brand");
        imgMark.Source = (ImageSource)FindResource("GzMark");
        imgMark.Source = ((DrawingImage)imgMark.Source).Clone();
    }

    private void RenderSubscription()
    {
        var sub = _vm.Primary;
        if (sub is null)
        {
            return;
        }
        var meta = _vm.Meta;
        txtSubTitle.Text = meta?.Title ?? (sub.Remarks.IsNullOrEmpty() ? T.Get("sub.fallback") : sub.Remarks);

        barUsage.Visibility = Visibility.Collapsed;
        txtOverCap.Visibility = Visibility.Collapsed;
        if (meta?.UsedBytes is not { } used)
        {
            txtUsage.Text = T.Get("sub.usageUnknown");
        }
        else if (meta.TotalBytes is not > 0)
        {
            // Absent or 0 total: the panel contract is unknown, so neither unlimited nor exhausted is claimed.
            txtUsage.Text = T.F("sub.usedNoCap", Bytes(used));
        }
        else
        {
            var total = meta.TotalBytes.Value;
            txtUsage.Text = T.F("sub.usedOf", Bytes(used), Bytes(total));
            barUsage.Value = Math.Clamp((double)used / total, 0, 1);
            barUsage.Visibility = Visibility.Visible;
            if (used > total)
            {
                txtOverCap.Text = T.Get("sub.overCap");
                txtOverCap.Visibility = Visibility.Visible;
            }
        }

        if (meta?.ExpireEpochSec is not { } exp)
        {
            txtExpiry.Text = T.Get("sub.expiryUnknown");
        }
        else
        {
            var at = DateTimeOffset.FromUnixTimeSeconds(exp);
            var remaining = at - DateTimeOffset.Now;
            txtExpiry.Text = remaining <= TimeSpan.Zero ? T.F("sub.expired", Date(at))
                : remaining < TimeSpan.FromDays(1) ? T.Get("sub.expiresToday")
                : T.F("sub.expiresIn", Num((int)remaining.TotalDays), Date(at));
        }
        txtUpdated.Text = meta is { FetchedAtMs: > 0 }
            ? T.F("sub.updatedAt", Date(DateTimeOffset.FromUnixTimeMilliseconds(meta.FetchedAtMs), withTime: true))
            : T.Get("sub.neverUpdated");
        txtMoreSubs.Text = _vm.OtherSubs > 0 ? T.F("sub.more", Num(_vm.OtherSubs)) : "";
        txtMoreSubs.Visibility = _vm.OtherSubs > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>One row of the v2rayN-style server table.</summary>
    private sealed record ServerRow(string Id, int Index, string Type, string Remarks, string Address, string Delay,
        System.Windows.Media.Brush DelayBrush, int Port, string Transport, string Tls);

    private IReadOnlyList<ServerOption>? _tableServers;
    private IReadOnlyDictionary<string, int>? _tableDelays;

    private void RenderTable()
    {
        var table = _vm.Settings.ServerTable;
        panelTable.Visibility = table ? Visibility.Visible : Visibility.Collapsed;
        cmbServer.Visibility = table ? Visibility.Collapsed : Visibility.Visible;
        btnViewSimple.FontWeight = table ? FontWeights.Normal : FontWeights.Bold;
        btnViewTable.FontWeight = table ? FontWeights.Bold : FontWeights.Normal;
        chkAuto.IsChecked = _vm.Settings.AutoSelect;
        btnTestDelays.Content = T.Get(_vm.DelayTesting ? "delays.testing" : "delays.test");
        btnTestDelays.IsEnabled = !_vm.DelayTesting;
        btnFindIp.Content = T.Get("cleanip.button");
        var cleanCount = _vm.CleanIpServerCount;
        btnRemoveCleanIps.Content = T.F("cleanip.remove", Num(cleanCount));
        btnRemoveCleanIps.Visibility = cleanCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!table)
        {
            return;
        }
        // Rebuild rows only when the list or the results change (Render runs on every property change).
        if (!ReferenceEquals(_tableServers, _vm.Servers) || !ReferenceEquals(_tableDelays, _vm.ServerDelays))
        {
            _tableServers = _vm.Servers;
            _tableDelays = _vm.ServerDelays;
            var good = (System.Windows.Media.Brush)FindResource("Gz.Brand");
            var bad = (System.Windows.Media.Brush)FindResource("Gz.Error");
            var muted = (System.Windows.Media.Brush)FindResource("Gz.Muted");
            gridServers.ItemsSource = _vm.Servers.Select((s, i) =>
            {
                var has = _vm.ServerDelays.TryGetValue(s.Id, out var d);
                var brush = !has ? muted : d < 0 ? bad : d <= 500 ? good : bad;
                return new ServerRow(s.Id, i + 1, s.Type, s.Name, s.Address, has ? d.ToString(CultureInfo.InvariantCulture) : "",
                    brush, s.Port, s.Transport, s.Tls);
            }).ToList();
        }
        gridServers.SelectedItem = gridServers.Items.Cast<ServerRow>().FirstOrDefault(r => r.Id == _vm.SelectedId);
    }

    /// <summary>Clean IP finder dialog for the server selected in the table (or the current one).</summary>
    private void ShowCleanIp()
    {
        var id = (gridServers.SelectedItem as ServerRow)?.Id ?? _vm.SelectedId;
        var server = _vm.Servers.FirstOrDefault(s => s.Id == id);
        var panel = new StackPanel { MinWidth = 460, MaxWidth = 560 };
        panel.Children.Add(TitleText(T.Get("cleanip.title")));
        panel.Children.Add(Body(T.Get("cleanip.body"), muted: true));
        if (server is null || !server.CanFindIp)
        {
            panel.Children.Add(Body(T.Get("cleanip.notCandidate")));
            panel.Children.Add(Btn(T.Get("add.cancel"), "GzText", (_, _) => CloseOverlay()));
            OpenOverlay(panel);
            return;
        }
        panel.Children.Add(Body(T.F("cleanip.server", server.Name)));
        var fofa = new CheckBox { Content = T.Get("cleanip.fofa"), IsChecked = _vm.Settings.CleanIpUseFofa, Style = (Style)FindResource("MaterialDesignCheckBox"), Margin = new Thickness(0, 0, 0, 6) };
        var country = new TextBox { Text = _vm.Settings.CleanIpCountry, Width = 60, MaxLength = 2, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(8, 0, 8, 0) };
        var countryRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        countryRow.Children.Add(new TextBlock { Text = T.Get("cleanip.country"), VerticalAlignment = VerticalAlignment.Center });
        countryRow.Children.Add(country);
        Toggled(fofa, () => country.IsEnabled = fofa.IsChecked == true);
        country.IsEnabled = fofa.IsChecked == true;
        panel.Children.Add(fofa);
        panel.Children.Add(countryRow);
        var progress = Body("");
        var list = new StackPanel { FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 0, 8) };
        panel.Children.Add(progress);
        panel.Children.Add(list);
        var row = new UniformGrid { Columns = 2 };
        CancellationTokenSource? cts = null;
        List<CleanIpFinder.Result> best = [];
        Button? add = null;
        var start = Btn(T.Get("cleanip.start"), "GzButton", async (sender, _) =>
        {
            var b = (Button)sender;
            if (cts is not null)
            {
                cts.Cancel();
                return;
            }
            cts = new CancellationTokenSource();
            _vm.SetCleanIpOptions(fofa.IsChecked == true, country.Text);
            country.Text = _vm.Settings.CleanIpCountry;
            b.Content = T.Get("cleanip.cancel");
            add!.Visibility = Visibility.Collapsed;
            list.Children.Clear();
            try
            {
                var results = await _vm.FindCleanIpsAsync(server.Id, 80, (done, total, ok) =>
                    Dispatcher.BeginInvoke(() => progress.Text = T.F("cleanip.progress", Num(done), Num(total), Num(ok))), cts.Token);
                best = results.Where(r => r.TlsOk).Take(5).ToList();
                if (best.Count == 0)
                {
                    progress.Text = T.Get("cleanip.none");
                }
                else
                {
                    list.Children.Add(new TextBlock { Text = T.Get("cleanip.found"), FlowDirection = T.IsFa ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 0, 4) });
                    foreach (var r in best)
                    {
                        list.Children.Add(new TextBlock { Text = $"{r.Ip}    {r.LatencyMs} ms", FontFamily = new FontFamily("Consolas"), Margin = new Thickness(8, 1, 0, 1) });
                    }
                    add.Content = T.F("cleanip.add", Num(best.Count));
                    add.Visibility = Visibility.Visible;
                }
            }
            finally
            {
                cts.Dispose();
                cts = null;
                b.Content = T.Get("cleanip.start");
            }
        }, new Thickness(6, 4, 0, 4));
        add = Btn("", "GzOutline", async (_, _) =>
        {
            var n = await _vm.AddCleanIpServersAsync(server.Id, best);
            CloseOverlay();
            ShowToast(T.F("cleanip.added", Num(n)));
        });
        add.Visibility = Visibility.Collapsed;
        row.Children.Add(Btn(T.Get("add.cancel"), "GzText", (_, _) => { cts?.Cancel(); CloseOverlay(); }, new Thickness(0, 4, 6, 4)));
        row.Children.Add(start);
        panel.Children.Add(add);
        panel.Children.Add(row);
        OpenOverlay(panel);
    }

    private async Task OnServerPicked()
    {
        if (_renderingServers || cmbServer.SelectedItem is not ComboBoxItem item)
        {
            return;
        }
        var tag = (string)item.Tag;
        if (tag == "auto")
        {
            _vm.SetAutoSelect(true);
            Render();
        }
        else
        {
            await _vm.SelectAsync(tag);
        }
    }

    /// <summary>
    /// Runs <paramref name="onChange"/> when the box is checked or unchecked by any means: mouse, keyboard,
    /// or UI Automation (screen readers toggle without a Click event). Changes made inside the handler
    /// itself (e.g. putting the box back) do not re-enter it.
    /// </summary>
    private static void Toggled(CheckBox box, Action onChange)
    {
        var busy = false;
        RoutedEventHandler h = (_, _) =>
        {
            if (busy)
            {
                return;
            }
            busy = true;
            try
            {
                onChange();
            }
            finally
            {
                busy = false;
            }
        };
        box.Checked += h;
        box.Unchecked += h;
    }

    // ---------- formatting ----------

    private static CultureInfo Culture => T.IsFa ? new CultureInfo("fa-IR") : CultureInfo.CurrentCulture;

    private static string Digits(string s) =>
        T.IsFa ? string.Concat(s.Select(c => c is >= '0' and <= '9' ? (char)('۰' + (c - '0')) : c == '.' ? '٫' : c)) : s;

    private static string Num(int n) => Digits(n.ToString(CultureInfo.InvariantCulture));

    private static string Bytes(long value)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double v = value;
        var i = 0;
        while (v >= 1024 && i < units.Length - 1)
        {
            v /= 1024;
            i++;
        }
        var num = v.ToString(i == 0 ? "0" : "0.#", CultureInfo.InvariantCulture);
        return $"{Digits(num)} {units[i]}";
    }

    /// <summary>Persian (solar hijri) calendar for Persian UI, local calendar otherwise.</summary>
    private static string Date(DateTimeOffset at, bool withTime = false)
    {
        var local = at.LocalDateTime;
        var text = local.ToString(withTime ? "d MMMM yyyy، HH:mm" : "d MMMM yyyy", Culture);
        if (!T.IsFa)
        {
            text = local.ToString(withTime ? "d MMM yyyy, HH:mm" : "d MMM yyyy", CultureInfo.CurrentCulture);
        }
        return Digits(text);
    }

    // ---------- splash & toast ----------

    private void PlaySplash()
    {
        var sb = new Storyboard();
        void Fade(UIElement target, double from, double to, double beginMs, double durMs)
        {
            var a = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(durMs)) { BeginTime = TimeSpan.FromMilliseconds(beginMs) };
            Storyboard.SetTarget(a, target);
            Storyboard.SetTargetProperty(a, new PropertyPath(OpacityProperty));
            sb.Children.Add(a);
        }
        Fade(splashFa, 0, 1, 0, 350);
        Fade(splashFa, 1, 0, 800, 250);
        Fade(splashEn, 0, 1, 900, 350);
        Fade(splash, 1, 0, 1650, 300);
        sb.Completed += (_, _) => splash.Visibility = Visibility.Collapsed;
        sb.Begin();
    }

    private void ShowToast(string message)
    {
        toastText.Text = message;
        toast.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    // ---------- overlays ----------

    private void OpenOverlay(UIElement content)
    {
        overlayContent.Content = content;
        overlay.Visibility = Visibility.Visible;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            (content as FrameworkElement)?.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)));
    }

    private void CloseOverlay()
    {
        overlay.Visibility = Visibility.Collapsed;
        overlayContent.Content = null;
    }

    private TextBlock TitleText(string text) => new() { Text = text, FontSize = 20, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 14), TextWrapping = TextWrapping.Wrap };

    private TextBlock Body(string text, bool muted = false) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, 10),
        LineHeight = 24,
        Foreground = (Brush)FindResource(muted ? "Gz.Muted" : "Gz.OnSurface"),
    };

    private Button Btn(string text, string style, RoutedEventHandler onClick, Thickness? margin = null)
    {
        var b = new Button { Content = text, Style = (Style)FindResource(style), Margin = margin ?? new Thickness(0, 4, 0, 4) };
        b.Click += onClick;
        return b;
    }

    private void ShowAdd()
    {
        var panel = new StackPanel { MinWidth = 420 };
        panel.Children.Add(TitleText(T.Get("add.title")));
        var box = new TextBox
        {
            FlowDirection = FlowDirection.LeftToRight,
            FontSize = 14,
            Margin = new Thickness(0, 0, 0, 10),
            Style = (Style)FindResource("MaterialDesignOutlinedTextBox"),
        };
        MaterialDesignThemes.Wpf.HintAssist.SetHint(box, T.Get("add.hint"));
        panel.Children.Add(box);
        var row = new UniformGrid { Columns = 3 };
        // The clipboard is read only when the user presses "Paste".
        row.Children.Add(Btn(T.Get("add.paste"), "GzOutline", (_, _) => box.Text = WindowsUtils.GetClipboardData()?.Trim() ?? "", new Thickness(0, 4, 6, 4)));
        row.Children.Add(Btn(T.Get("add.cancel"), "GzText", (_, _) => CloseOverlay(), new Thickness(6, 4, 6, 4)));
        Button? submit = null;
        submit = Btn(T.Get("add.submit"), "GzButton", async (_, _) =>
        {
            submit!.IsEnabled = false;
            if (await _vm.AddAsync(box.Text))
            {
                CloseOverlay();
            }
            submit.IsEnabled = true;
        }, new Thickness(6, 4, 0, 4));
        row.Children.Add(submit);
        panel.Children.Add(row);
        OpenOverlay(panel);
        box.Focus();
    }

    private void ShowPort()
    {
        var panel = new StackPanel { MinWidth = 400 };
        panel.Children.Add(TitleText(T.Get("port.title")));
        panel.Children.Add(Body(T.Get("port.body"), muted: true));
        var box = new TextBox
        {
            Text = _vm.LocalPort.ToString(CultureInfo.InvariantCulture),
            FlowDirection = FlowDirection.LeftToRight,
            FontSize = 15,
            Margin = new Thickness(0, 0, 0, 10),
            Style = (Style)FindResource("MaterialDesignOutlinedTextBox"),
        };
        panel.Children.Add(box);
        var row = new UniformGrid { Columns = 2 };
        row.Children.Add(Btn(T.Get("add.cancel"), "GzText", (_, _) => CloseOverlay(), new Thickness(0, 4, 6, 4)));
        row.Children.Add(Btn(T.Get("port.save"), "GzButton", async (_, _) =>
        {
            if (int.TryParse(box.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port)
                && await _vm.ChangePortAsync(port))
            {
                CloseOverlay();
            }
        }, new Thickness(6, 4, 0, 4)));
        panel.Children.Add(row);
        OpenOverlay(panel);
        box.Focus();
        box.SelectAll();
    }

    /// <summary>Windows notification via the tray (follows system notification and Do Not Disturb settings).</summary>
    private void NotifyNews(List<ChannelPost> posts)
    {
        var latest = posts[^1];
        var title = posts.Count > 1 ? T.F("news.many", Num(posts.Count)) : T.Get("news.one");
        var body = latest.Text.Length > 0 ? latest.Text : T.Get("news.mediaOnly");
        GozarShell.ShowTrayNotification?.Invoke(title, body.Length > 240 ? body[..240] + "…" : body);
        Render();
    }

    public void ShowNews()
    {
        ShowHide(true);
        _vm.MarkNewsRead();
        var panel = new StackPanel { MinWidth = 480 };
        panel.Children.Add(TitleText(T.Get("news.title")));
        panel.Children.Add(Body(_vm.News.LastSyncMs > 0
            ? T.F("news.synced", Date(DateTimeOffset.FromUnixTimeMilliseconds(_vm.News.LastSyncMs), withTime: true))
            : T.Get("news.hint"), muted: true));
        if (_vm.News.Posts.Count == 0)
        {
            panel.Children.Add(Body(T.Get("news.empty")));
        }
        foreach (var p in _vm.News.Posts.OrderByDescending(p => p.Id))
        {
            var card = new StackPanel { Margin = new Thickness(0, 6, 0, 6) };
            if (p.EpochSec > 0)
            {
                card.Children.Add(new TextBlock { Text = Date(DateTimeOffset.FromUnixTimeSeconds(p.EpochSec), withTime: true), FontSize = 12, Foreground = (Brush)FindResource("Gz.Muted") });
            }
            if (p.Text.Length > 0)
            {
                // Channel text is untrusted: plain TextBlock only, no links or markup are interpreted.
                card.Children.Add(new TextBlock { Text = p.Text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4), LineHeight = 22 });
            }
            if (p.HasMedia)
            {
                card.Children.Add(new TextBlock { Text = T.Get("news.mediaNote"), FontSize = 12, Foreground = (Brush)FindResource("Gz.Muted") });
            }
            var url = p.Url;
            card.Children.Add(Btn(T.Get("news.openTg"), "GzText", (_, _) => ProcUtils.ProcessStart(url)));
            panel.Children.Add(new Border { Child = card, Background = (Brush)FindResource("Gz.Surface"), CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 10, 14, 6), Margin = new Thickness(0, 4, 0, 4) });
        }
        panel.Children.Add(Btn(T.Get("close"), "GzText", (_, _) => CloseOverlay()));
        OpenOverlay(panel);
        Render();
    }

    /// <summary>Telegram's own blue: every support row opens Telegram.</summary>
    private static readonly SolidColorBrush TelegramBlue = new(Color.FromRgb(0x22, 0x9E, 0xD9));

    // Same 24×24 icons as the Android app (Telegram logo, person, cart, shield).
    private const string IconTelegram = "M11.944,0A12,12 0 0 0 0,12a12,12 0 0 0 12,12 12,12 0 0 0 12,-12A12,12 0 0 0 12,0a12,12 0 0 0 -0.056,0zM16.906,7.224c0.1,-0.002 0.321,0.023 0.465,0.14a0.506,0.506 0 0 1 0.171,0.325c0.016,0.093 0.036,0.306 0.02,0.472 -0.18,1.898 -0.962,6.502 -1.36,8.627 -0.168,0.9 -0.499,1.201 -0.82,1.23 -0.696,0.065 -1.225,-0.46 -1.9,-0.902 -1.056,-0.693 -1.653,-1.124 -2.678,-1.8 -1.185,-0.78 -0.417,-1.21 0.258,-1.91 0.177,-0.184 3.247,-2.977 3.307,-3.23 0.007,-0.032 0.014,-0.15 -0.056,-0.212s-0.174,-0.041 -0.249,-0.024c-0.106,0.024 -1.793,1.14 -5.061,3.345 -0.48,0.33 -0.913,0.49 -1.302,0.48 -0.428,-0.008 -1.252,-0.241 -1.865,-0.44 -0.752,-0.245 -1.349,-0.374 -1.297,-0.789 0.027,-0.216 0.325,-0.437 0.893,-0.663 3.498,-1.524 5.83,-2.529 6.998,-3.014 3.332,-1.386 4.025,-1.627 4.476,-1.635z";
    private const string IconPerson = "M12,4A4,4 0 0 1 16,8A4,4 0 0 1 12,12A4,4 0 0 1 8,8A4,4 0 0 1 12,4M12,14C16.42,14 20,15.79 20,18V20H4V18C4,15.79 7.58,14 12,14Z";
    private const string IconCart = "M17,18C15.89,18 15,18.89 15,20A2,2 0 0 0 17,22A2,2 0 0 0 19,20C19,18.89 18.1,18 17,18M1,2V4H3L6.6,11.59L5.24,14.04C5.09,14.32 5,14.65 5,15A2,2 0 0 0 7,17H19V15H7.42A0.25,0.25 0 0 1 7.17,14.75C7.17,14.7 7.18,14.66 7.2,14.63L8.1,13H15.55C16.3,13 16.96,12.58 17.3,11.97L20.88,5.5C20.95,5.34 21,5.17 21,5A1,1 0 0 0 20,4H5.21L4.27,2M7,18C5.89,18 5,18.89 5,20A2,2 0 0 0 7,22A2,2 0 0 0 9,20C9,18.89 8.1,18 7,18Z";
    private const string IconShield = "M12,1L3,5v6c0,5.55 3.84,10.74 9,12 5.16,-1.26 9,-6.45 9,-12V5L12,1zM10,17l-4,-4 1.41,-1.41L10,14.17l6.59,-6.59L18,9l-8,8z";

    /// <summary>Round tinted badge with an icon: the app's "sticker" style (same set as Android).</summary>
    private static Border IconBadge(string pathData, Brush tint, double size = 40)
    {
        var bg = tint is SolidColorBrush sc ? new SolidColorBrush(Color.FromArgb(0x33, sc.Color.R, sc.Color.G, sc.Color.B)) : Brushes.Transparent;
        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size / 2),
            Background = bg,
            Child = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(pathData),
                Fill = tint,
                Stretch = Stretch.Uniform,
                Width = size * 0.55,
                Height = size * 0.55,
                FlowDirection = FlowDirection.LeftToRight,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        };
    }

    /// <summary>A support row: badge, title, subtitle and an LTR username at the far end.</summary>
    private Button BadgeButton(string icon, Brush tint, string title, string subtitle, string? detail, RoutedEventHandler onClick)
    {
        // Fixed width so the username sits at the far end of every row, aligned.
        var grid = new Grid { Width = 380 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var badge = IconBadge(icon, tint);
        grid.Children.Add(badge);
        var text = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = subtitle, FontSize = 12, Foreground = (Brush)FindResource("Gz.Muted"), TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);
        if (detail != null)
        {
            var d = new TextBlock { Text = detail, FontSize = 12, Foreground = (Brush)FindResource("Gz.Muted"), FlowDirection = FlowDirection.LeftToRight, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(d, 2);
            grid.Children.Add(d);
        }
        var b = new Button
        {
            Content = grid,
            Style = (Style)FindResource("GzOutline"),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Height = double.NaN,
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 4, 0, 4),
        };
        // Grid content has no text of its own for screen readers; give the button its title.
        System.Windows.Automation.AutomationProperties.SetName(b, title);
        b.Click += onClick;
        return b;
    }

    /// <summary>
    /// Owner's order: official channel, then the admin, then the shop/support bot (buying, renewing and
    /// bot support are one Telegram account, so one button). The Telegram helper route has its own button.
    /// </summary>
    private void ShowSupport()
    {
        var panel = new StackPanel { MinWidth = 420 };
        panel.Children.Add(TitleText(T.Get("support")));
        void Item(string icon, string key, TgLink link) =>
            panel.Children.Add(BadgeButton(icon, TelegramBlue, T.Get(key), T.Get(key + ".desc"), "@" + link.Username, (_, _) => { TgLink.Open(link); CloseOverlay(); }));
        Item(IconTelegram, "support.channel", TgLink.Channel);
        Item(IconPerson, "support.admin", TgLink.Admin);
        Item(IconCart, "support.shop", TgLink.Bot);
        panel.Children.Add(Btn(T.Get("close"), "GzText", (_, _) => CloseOverlay()));
        OpenOverlay(panel);
    }

    /// <summary>The Telegram helper route on its own panel.</summary>
    private void ShowTelegramHelper()
    {
        var panel = new StackPanel { MinWidth = 420 };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        head.Children.Add(IconBadge(IconShield, (Brush)FindResource("Gz.Brand"), 46));
        var title = TitleText(T.Get("tg.title"));
        title.Margin = new Thickness(12, 0, 0, 0);
        title.VerticalAlignment = VerticalAlignment.Center;
        head.Children.Add(title);
        panel.Children.Add(head);
        panel.Children.Add(new TextBlock { Text = T.Get("tg.short"), FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        panel.Children.Add(Body(T.Get("tg.desc"), muted: true));
        var tgToggle = new CheckBox { Content = T.Get("tg.enable"), IsChecked = _vm.TelegramHelperOn, Style = (Style)FindResource("MaterialDesignCheckBox"), Margin = new Thickness(0, 4, 0, 4) };
        var add = Btn(T.Get("tg.add"), "GzButton", (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo(_vm.TelegramLink) { UseShellExecute = true });
            }
            catch (System.ComponentModel.Win32Exception)
            {
                ShowToast(T.Get("tg.noTelegram"));
            }
        });
        add.IsEnabled = _vm.TelegramHelperOn;
        Toggled(tgToggle, () =>
        {
            var on = _vm.SetTelegramHelper(tgToggle.IsChecked == true);
            tgToggle.IsChecked = on;
            add.IsEnabled = on;
        });
        panel.Children.Add(tgToggle);
        panel.Children.Add(add);
        panel.Children.Add(Body(T.Get("tg.steps"), muted: true));
        panel.Children.Add(Body(T.Get("tg.auto.note"), muted: true));

        // Built-in Worker is always used; the user may add their own (e.g. if the built-in one is filtered).
        panel.Children.Add(new Separator { Margin = new Thickness(0, 6, 0, 8) });
        panel.Children.Add(Body(T.Get("tg.worker.title")));
        panel.Children.Add(Body(T.F("tg.worker.builtin", GozarSettings.BuiltInTelegramWorker), muted: true));
        var workerBox = new TextBox
        {
            Text = _vm.Settings.CustomTelegramWorker,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Thickness(0, 0, 0, 6),
            Style = (Style)FindResource("MaterialDesignOutlinedTextBox"),
        };
        MaterialDesignThemes.Wpf.HintAssist.SetHint(workerBox, T.Get("tg.worker.hint"));
        System.Windows.Automation.AutomationProperties.SetName(workerBox, T.Get("tg.worker.title"));
        panel.Children.Add(workerBox);
        panel.Children.Add(Btn(T.Get("tg.worker.save"), "GzOutline", (_, _) =>
            ShowToast(_vm.SetCustomWorker(workerBox.Text) ? T.Get("tg.worker.saved") : T.Get("tg.worker.invalid"))));
        panel.Children.Add(Btn(T.Get("close"), "GzText", (_, _) => CloseOverlay()));
        OpenOverlay(panel);
    }

    private void ShowModeChoice()
    {
        var panel = new StackPanel { MinWidth = 440 };
        panel.Children.Add(TitleText(T.Get("mode.pick.title")));
        panel.Children.Add(Body(T.Get("mode.pick.body"), muted: true));
        void Option(GozarConnectMode mode, string title, string desc)
        {
            var b = Btn(title, "GzOutline", async (_, _) => { CloseOverlay(); await _vm.SetModeAsync(mode, connect: true); });
            panel.Children.Add(b);
            panel.Children.Add(Body(desc, muted: true));
        }
        Option(GozarConnectMode.SystemProxy, T.Get("mode.proxy"), T.Get("mode.proxy.desc"));
        Option(GozarConnectMode.Tun, T.Get("mode.tun"), T.Get("mode.tun.desc"));
        panel.Children.Add(Btn(T.Get("add.cancel"), "GzText", (_, _) => CloseOverlay()));
        OpenOverlay(panel);
    }

    private void ShowSettings()
    {
        var s = _vm.Settings;
        var panel = new StackPanel { MinWidth = 440 };
        panel.Children.Add(TitleText(T.Get("settings")));

        panel.Children.Add(Body(T.Get("theme"), muted: true));
        foreach (var (mode, key) in new[] { (GozarThemeMode.System, "theme.system"), (GozarThemeMode.Light, "theme.light"), (GozarThemeMode.Dark, "theme.dark") })
        {
            var rb = new RadioButton { Content = T.Get(key), GroupName = "theme", IsChecked = s.Theme == mode, Style = (Style)FindResource("GzRadio") };
            rb.Checked += (_, _) => { s.Theme = mode; s.Save(); GozarTheme.Apply(mode); Render(); };
            panel.Children.Add(rb);
        }

        panel.Children.Add(new Separator { Margin = new Thickness(0, 10, 0, 10) });
        panel.Children.Add(Body(T.Get("mode"), muted: true));
        foreach (var (mode, key) in new[] { (GozarConnectMode.SystemProxy, "mode.proxy"), (GozarConnectMode.Tun, "mode.tun") })
        {
            var rb = new RadioButton { Content = T.Get(key), ToolTip = T.Get(key + ".desc"), GroupName = "cmode", IsChecked = s.ConnectMode == mode, Style = (Style)FindResource("GzRadio") };
            rb.Checked += async (_, _) => await _vm.SetModeAsync(mode, false);
            panel.Children.Add(rb);
        }

        panel.Children.Add(new Separator { Margin = new Thickness(0, 10, 0, 10) });
        panel.Children.Add(Body(T.Get("language"), muted: true));
        var langRow = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (code, label) in new[] { ("fa", "فارسی"), ("en", "English") })
        {
            var rb = new RadioButton { Content = label, GroupName = "lang", Margin = new Thickness(0, 0, 18, 0), IsChecked = T.IsFa == (code == "fa"), Style = (Style)FindResource("GzRadio") };
            rb.Checked += async (_, _) =>
            {
                var cfg = AppManager.Instance.Config;
                if (cfg.UiItem.CurrentLanguage == code)
                {
                    return;
                }
                cfg.UiItem.CurrentLanguage = code;
                await ConfigHandler.SaveConfig(cfg);
                ShowToast(T.Get("language.restart"));
            };
            langRow.Children.Add(rb);
        }
        panel.Children.Add(langRow);

        panel.Children.Add(new Separator { Margin = new Thickness(0, 10, 0, 10) });
        var iran = new CheckBox { Content = T.Get("routing.iranDirect"), IsChecked = s.IranDirect, Style = (Style)FindResource("MaterialDesignCheckBox"), Margin = new Thickness(0, 4, 0, 2) };
        Toggled(iran, async () => await _vm.SetIranDirectAsync(iran.IsChecked == true));
        panel.Children.Add(iran);
        panel.Children.Add(Body(T.Get("routing.iranDirect.desc"), muted: true));

        var auto = new CheckBox { Content = T.Get("autoSelect"), IsChecked = s.AutoSelect, Style = (Style)FindResource("MaterialDesignCheckBox"), Margin = new Thickness(0, 4, 0, 2) };
        Toggled(auto, () => { _vm.SetAutoSelect(auto.IsChecked == true); Render(); });
        panel.Children.Add(auto);
        panel.Children.Add(Body(T.Get("auto.desc") + " " + T.Get("auto.note"), muted: true));

        var startup = new CheckBox { Content = T.Get("autorun"), IsChecked = AppManager.Instance.Config.GuiItem.AutoRun, Style = (Style)FindResource("MaterialDesignCheckBox"), Margin = new Thickness(0, 4, 0, 2) };
        Toggled(startup, async () =>
        {
            var cfg = AppManager.Instance.Config;
            cfg.GuiItem.AutoRun = startup.IsChecked == true;
            await AutoStartupHandler.UpdateTask(cfg);
            await ConfigHandler.SaveConfig(cfg);
        });
        panel.Children.Add(startup);
        panel.Children.Add(Body(T.Get("autorun.desc"), muted: true));

        var kill = new CheckBox { Content = T.Get("kill.title"), IsChecked = s.KillSwitch, Style = (Style)FindResource("MaterialDesignCheckBox"), Margin = new Thickness(0, 4, 0, 2) };
        Toggled(kill, () => _vm.SetKillSwitch(kill.IsChecked == true));
        panel.Children.Add(kill);
        panel.Children.Add(Body(T.Get("kill.desc"), muted: true));

        // FOFA key for the clean IP finder. A PasswordBox: no key (built-in or saved) is ever shown.
        panel.Children.Add(new TextBlock { Text = T.Get("cleanip.key"), FontWeight = FontWeights.Bold, Margin = new Thickness(0, 10, 0, 4) });
        var keyState = Body(T.Get(s.CleanIpFofaKey is null ? "cleanip.key.builtin" : "cleanip.key.custom"), muted: true);
        var keyBox = new PasswordBox { FlowDirection = FlowDirection.LeftToRight, MaxLength = 64, Margin = new Thickness(0, 0, 0, 6) };
        panel.Children.Add(keyBox);
        panel.Children.Add(Btn(T.Get("cleanip.key.save"), "GzOutline", (_, _) =>
        {
            var input = keyBox.Password;
            if (!_vm.SetFofaKey(input))
            {
                ShowToast(T.Get("cleanip.key.invalid"));
                return;
            }
            keyBox.Clear();
            keyState.Text = T.Get(s.CleanIpFofaKey is null ? "cleanip.key.builtin" : "cleanip.key.custom");
            ShowToast(T.Get(s.CleanIpFofaKey is null ? "cleanip.key.cleared" : "cleanip.key.saved"));
        }));
        panel.Children.Add(keyState);

        var tech = new CheckBox { Content = T.Get("technical"), IsChecked = s.TechnicalMode, Style = (Style)FindResource("MaterialDesignCheckBox"), Margin = new Thickness(0, 4, 0, 2) };
        Toggled(tech, () => { s.TechnicalMode = tech.IsChecked == true; s.Save(); });
        panel.Children.Add(tech);
        panel.Children.Add(Body(T.Get("technical.desc"), muted: true));

        panel.Children.Add(new Separator { Margin = new Thickness(0, 10, 0, 10) });
        panel.Children.Add(Btn(T.Get("guide"), "GzOutline", (_, _) => { CloseOverlay(); ShowGuide(); }));
        panel.Children.Add(Btn(T.Get("advanced"), "GzOutline", (_, _) => { CloseOverlay(); _openAdvanced(); }));
        panel.Children.Add(Btn(T.Get("exit"), "GzText", async (_, _) => await AppManager.Instance.AppExitAsync(true)));
        panel.Children.Add(Btn(T.Get("close"), "GzText", (_, _) => CloseOverlay()));
        OpenOverlay(panel);
    }

    private void ShowGuide()
    {
        _guideIndex = 0;
        RenderGuide();
    }

    private void RenderGuide()
    {
        const int count = 5;
        var i = _guideIndex;
        var panel = new StackPanel { MinWidth = 460 };
        panel.Children.Add(new TextBlock { Text = T.F("guide.step", Num(i + 1), Num(count)), Foreground = (Brush)FindResource("Gz.Muted") });
        panel.Children.Add(new ProgressBar { Value = (i + 1.0) / count, Maximum = 1, Height = 4, Margin = new Thickness(0, 8, 0, 16), Foreground = (Brush)FindResource("Gz.Brand") });
        panel.Children.Add(new Image { Source = (ImageSource)FindResource("GzMark"), Height = 64, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 0, 12) });
        panel.Children.Add(TitleText(T.Get($"guide{i + 1}.title")));
        panel.Children.Add(Body(T.Get($"guide{i + 1}.body")));
        if (i == 0)
        {
            panel.Children.Add(Btn(T.Get("guide.buyAction"), "GzOutline", (_, _) => TgLink.Open(TgLink.Bot)));
        }
        var nav = new UniformGrid { Columns = 3, Margin = new Thickness(0, 12, 0, 0) };
        nav.Children.Add(Btn(T.Get("guide.skip"), "GzText", (_, _) => FinishGuide()));
        nav.Children.Add(i > 0 ? Btn(T.Get("guide.prev"), "GzOutline", (_, _) => { _guideIndex--; RenderGuide(); }, new Thickness(6, 4, 6, 4)) : new Border());
        nav.Children.Add(Btn(T.Get(i == count - 1 ? "guide.done" : "guide.next"), "GzButton",
            (_, _) => { if (_guideIndex == count - 1) FinishGuide(); else { _guideIndex++; RenderGuide(); } }));
        panel.Children.Add(nav);
        OpenOverlay(panel);
    }

    private void FinishGuide()
    {
        _vm.Settings.GuideSeen = true;
        _vm.Settings.Save();
        CloseOverlay();
    }
}

/// <summary>Official gozartahrim Telegram destinations (docs/DECISIONS.md).</summary>
public sealed record TgLink(string Username)
{
    public static readonly TgLink Channel = new("gozartahrim");
    public static readonly TgLink Admin = new("mehrzero");
    public static readonly TgLink Bot = new("gozartahrimbot");

    /// <summary>Opens Telegram Desktop when installed (tg: handler), otherwise the https page.</summary>
    public static void Open(TgLink link)
    {
        try
        {
            Process.Start(new ProcessStartInfo($"tg://resolve?domain={link.Username}") { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            ProcUtils.ProcessStart($"https://t.me/{link.Username}");
        }
    }
}
