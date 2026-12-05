using v2rayN.Views;

namespace v2rayN.Gozar;

/// <summary>
/// Which window the tray and "show window" requests open. The upstream MainWindow still
/// loads (it owns the tray icon and engine bindings) but stays hidden unless opened as "advanced".
/// </summary>
public static class GozarShell
{
    public static GozarHomeWindow? Home { get; private set; }
    public static bool AdvancedOpen { get; set; }

    /// <summary>Launched by Windows startup: stay in the tray until the user opens the window.</summary>
    public static bool StartHidden { get; set; }

    /// <summary>Set by the tray view; shows a Windows notification from the gozar tray icon.</summary>
    public static Action<string, string>? ShowTrayNotification { get; set; }

    public static void Start(MainWindow upstream, MainWindowViewModel vm)
    {
        var homeVm = new GozarHomeViewModel(vm);
        Home = new GozarHomeWindow(homeVm, () =>
        {
            AdvancedOpen = true;
            upstream.ShowHideWindow(true);
        });
        if (StartHidden)
        {
            // WPF needs the window created for bindings; show it off-screen once, then hide.
            Home.ShowActivated = false;
            Home.WindowState = WindowState.Minimized;
            Home.Show();
            Home.Hide();
            Home.WindowState = WindowState.Normal;
            AppManager.Instance.ShowInTaskbar = false;
        }
        else
        {
            Home.Show();
        }
    }

    /// <summary>Returns true when the request was handled by the gozar window.</summary>
    public static bool RouteShowHide(bool show)
    {
        if (Home is null || AdvancedOpen)
        {
            return false;
        }
        Home.ShowHide(show);
        AppManager.Instance.ShowInTaskbar = show;
        return true;
    }
}
