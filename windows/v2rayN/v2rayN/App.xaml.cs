using v2rayN.Manager;
using v2rayN.Views;

namespace v2rayN;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App
{
    public static EventWaitHandle ProgramStarted;

    public App()
    {
        DispatcherUnhandledException += App_DispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
        TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;
    }

    /// <summary>
    /// Open only one process
    /// </summary>
    /// <param name="e"></param>
    protected override void OnStartup(StartupEventArgs e)
    {
        var exePathKey = Utils.GetMd5(Utils.GetExePath());

        var rebootas = e.Args.Any(t => t == Global.RebootAs);
        // gozar: installer/uninstaller helper runs must never block on UI or the single-instance check.
        var installerCall = e.Args.Contains(ServiceLib.Gozar.GozarStartup.EnableAutorunArg)
                            || e.Args.Contains(ServiceLib.Gozar.GozarStartup.DisableAutorunArg)
                            || e.Args.Contains(ServiceLib.Gozar.KillSwitch.ReleaseArg);
        // gozar: administrator rights were granted once (elevated tasks). A plain launch hands over to the
        // elevated "open" task instead of asking UAC again; that instance shows (or signals) the window.
        if (!rebootas && !installerCall && !Utils.IsAdministrator() && AutoStartupHandler.RunElevatedTask())
        {
            Environment.Exit(0);
            return;
        }
        bool bCreatedNew;
        try
        {
            ProgramStarted = new EventWaitHandle(false, EventResetMode.AutoReset, exePathKey, out bCreatedNew);
        }
        catch (UnauthorizedAccessException)
        {
            // An elevated gozar owns the event and no elevated task exists to hand over to.
            Environment.Exit(0);
            return;
        }
        if (!rebootas && !bCreatedNew && !installerCall)
        {
            ProgramStarted.Set();
            Environment.Exit(0);
            return;
        }

        if (!AppManager.Instance.InitApp())
        {
            if (installerCall)
            {
                Environment.Exit(1);
                return;
            }
            UI.Show($"Loading GUI configuration file is abnormal,please restart the application{Environment.NewLine}加载GUI配置文件异常,请重启应用");
            Environment.Exit(0);
            return;
        }

        // gozar: installer/uninstaller switches for "run at Windows startup".
        // Run on the thread pool: blocking on async code on the UI thread would deadlock.
        if (Task.Run(() => ServiceLib.Gozar.GozarStartup.HandleInstallerArgsAsync(AppManager.Instance.Config, e.Args)).GetAwaiter().GetResult())
        {
            Environment.Exit(0);
            return;
        }
        // gozar: elevated one-shot "restore internet" (from the app after a crash, or from the uninstaller).
        if (e.Args.Contains(ServiceLib.Gozar.KillSwitch.ReleaseArg))
        {
            Task.Run(() => ServiceLib.Gozar.KillSwitch.ReleaseAsync(ServiceLib.Gozar.GozarSettings.Load())).GetAwaiter().GetResult();
            Environment.Exit(0);
            return;
        }
        Gozar.GozarShell.StartHidden = e.Args.Contains(ServiceLib.Gozar.GozarStartup.AutostartArg);
        if (Utils.IsAdministrator())
        {
            // Keep the on-demand elevated task registered (also covers portable/first-elevation use).
            Task.Run(AutoStartupHandler.EnsureOpenTask);
        }
        // Windows shutting down / signing out: keep the kill switch block so nothing leaks while the
        // machine restarts; it is lifted only when the user disconnects or exits gozar on purpose.
        SessionEnding += (_, _) => ServiceLib.Gozar.KillSwitch.KeepOnExit = true;

        AppManager.Instance.WindowDialog = new WindowDialog();

        AppManager.Instance.InitComponents();

        RxAppBuilder.CreateReactiveUIBuilder()
            .WithWpf()
            .BuildApp();

        base.OnStartup(e);

        var mainWindowViewModel = new MainWindowViewModel();
        var viewFor = SimpleViewLocator.Instance.ResolveView(mainWindowViewModel);
        viewFor!.ViewModel = mainWindowViewModel;

        var mainWindow = (MainWindow)viewFor;
        // gozar: the upstream window loads hidden (tray + engine bindings); gozar's window is the UI.
        mainWindow.ShowActivated = false;
        mainWindow.Show();
        MainWindow = mainWindow;
        Gozar.GozarShell.Start(mainWindow, mainWindowViewModel);
    }

    private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Logging.SaveLog("App_DispatcherUnhandledException", e.Exception);
        e.Handled = true;
    }

    private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject != null)
        {
            Logging.SaveLog("CurrentDomain_UnhandledException", (Exception)e.ExceptionObject);
        }
    }

    private void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Logging.SaveLog("TaskScheduler_UnobservedTaskException", e.Exception);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Logging.SaveLog("OnExit");
        base.OnExit(e);
        Process.GetCurrentProcess().Kill();
    }
}
