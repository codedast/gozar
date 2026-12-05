namespace ServiceLib.Handler;

/// <summary>
/// Custom: Windows Firewall based kill switch.
/// When on, all outbound traffic is blocked by default (also before login and after a crash);
/// only this app, its cores, the TUN adapter and the local network are allowed.
/// The firewall state persists across reboots until it is turned off from the app.
/// </summary>
public static class KillSwitchHandler
{
    private static readonly string _tag = "KillSwitchHandler";
    private const string RuleGroup = "v2rayN KillSwitch";
    private static readonly SemaphoreSlim _lock = new(1, 1);

    public static async Task Apply(Config config)
    {
        if (!Utils.IsWindows() || !Utils.IsAdministrator())
        {
            return;
        }
        if (config.TunModeItem.EnableKillSwitch)
        {
            await Enable();
        }
        else
        {
            await Disable();
        }
    }

    public static async Task Enable()
    {
        var exeList = new List<string>();
        try
        {
            exeList.AddRange(Directory.GetFiles(Utils.StartupPath(), "*.exe", SearchOption.AllDirectories));
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
        var exePath = Utils.GetExePath();
        if (!exeList.Contains(exePath, StringComparer.OrdinalIgnoreCase))
        {
            exeList.Add(exePath);
        }

        var sb = new StringBuilder();
        sb.AppendLine("$ErrorActionPreference = 'SilentlyContinue'");
        sb.AppendLine($"$g = '{RuleGroup}'");
        sb.AppendLine("Remove-NetFirewallRule -Group $g");
        var i = 0;
        foreach (var exe in exeList)
        {
            sb.AppendLine($"New-NetFirewallRule -DisplayName \"$g app {i++}\" -Group $g -Direction Outbound -Action Allow -Program {PsQuote(exe)} | Out-Null");
        }
        // Local network (router, printers); loopback is always allowed by Windows
        sb.AppendLine("New-NetFirewallRule -DisplayName \"$g lan\" -Group $g -Direction Outbound -Action Allow -RemoteAddress LocalSubnet | Out-Null");
        // Everything routed into the TUN adapter goes through the proxy, so allow it
        sb.AppendLine("Get-NetAdapter -IncludeHidden | Where-Object { $_.Name -like '*singbox_tun*' -or $_.Name -like '*xray_tun*' } | ForEach-Object {");
        sb.AppendLine("  New-NetFirewallRule -DisplayName \"$g tun $($_.Name)\" -Group $g -Direction Outbound -Action Allow -InterfaceAlias $_.Name | Out-Null }");
        sb.AppendLine("Set-NetFirewallProfile -All -Enabled True -DefaultOutboundAction Block");

        await RunPowerShell(sb.ToString());
    }

    public static async Task Disable()
    {
        var script = $"$ErrorActionPreference = 'SilentlyContinue'\n"
            + "Set-NetFirewallProfile -All -DefaultOutboundAction NotConfigured\n"
            + $"Remove-NetFirewallRule -Group '{RuleGroup}'\n";
        await RunPowerShell(script);
    }

    /// <summary>
    /// Called after the core started: wait for the TUN adapter, then refresh the rules.
    /// </summary>
    public static async Task OnCoreStarted(Config config)
    {
        if (!Utils.IsWindows() || !Utils.IsAdministrator() || !config.TunModeItem.EnableKillSwitch)
        {
            return;
        }
        for (var n = 0; n < 20; n++)
        {
            if (System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Any(t =>
                    t.Name.Contains("singbox_tun", StringComparison.OrdinalIgnoreCase)
                    || t.Name.Contains("xray_tun", StringComparison.OrdinalIgnoreCase)))
            {
                break;
            }
            await Task.Delay(500);
        }
        await Enable();
    }

    private static string PsQuote(string s) => "'" + s.Replace("'", "''") + "'";

    private static async Task RunPowerShell(string script)
    {
        await _lock.WaitAsync();
        try
        {
            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-NonInteractive");
            psi.ArgumentList.Add("-ExecutionPolicy");
            psi.ArgumentList.Add("Bypass");
            psi.ArgumentList.Add("-EncodedCommand");
            psi.ArgumentList.Add(encoded);

            using var process = Process.Start(psi);
            if (process == null)
            {
                return;
            }
            var output = await process.StandardOutput.ReadToEndAsync();
            var error = await process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            if (!string.IsNullOrEmpty(error))
            {
                Logging.SaveLog($"{_tag} error: {error}");
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
        finally
        {
            _lock.Release();
        }
    }
}
