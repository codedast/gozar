namespace ServiceLib.Gozar;

/// <summary>Command-line switches used by the installer and by Windows startup.</summary>
public static class GozarStartup
{
    /// <summary>Added to the Windows startup entry: start hidden in the tray.</summary>
    public const string AutostartArg = "--autostart";

    /// <summary>Passed once by the installer (owner decision: run at Windows startup by default).</summary>
    public const string EnableAutorunArg = "--enable-autorun";

    /// <summary>Passed by the uninstaller to remove the startup entry.</summary>
    public const string DisableAutorunArg = "--disable-autorun";

    /// <summary>Applies an installer switch. Returns true when it handled one (the process then exits).</summary>
    public static async Task<bool> HandleInstallerArgsAsync(Config config, string[] args)
    {
        var enable = args.Contains(EnableAutorunArg);
        var disable = args.Contains(DisableAutorunArg);
        if (!enable && !disable)
        {
            return false;
        }
        config.GuiItem.AutoRun = enable;
        await AutoStartupHandler.UpdateTask(config);
        if (Utils.IsWindows())
        {
            // The installer runs elevated: grant administrator rights once (logon task + on-demand task),
            // so TUN and the kill switch work after every restart without asking again.
            if (enable)
            {
                AutoStartupHandler.EnsureOpenTask();
            }
            else
            {
                AutoStartupHandler.RemoveAllTasks();
            }
        }
        await ConfigHandler.SaveConfig(config);
        return true; // installer/uninstaller helper call: do the change and exit
    }
}
