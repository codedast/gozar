using System.Text.Json;

namespace ServiceLib.Gozar;

/// <summary>
/// Owner decision: a kill switch so the user's real IP never leaks. In TUN mode (already running
/// as administrator) gozar sets Windows Firewall to block all outbound traffic except:
///   • traffic on gozar's TUN adapter (everything the tunnel carries),
///   • gozar's own programs (the cores must reach the server),
///   • loopback, the local network and DHCP (so printers/router keep working).
/// If the tunnel drops or gozar crashes, the block stays and nothing leaves outside the tunnel.
/// Disconnecting, switching to System Proxy mode or exiting gozar puts the firewall back exactly
/// as it was (the previous default outbound action of each profile is saved first).
/// </summary>
public static class KillSwitch
{
    public const string RuleGroup = "gozar kill switch";
    public const string TunAlias = "singbox_tun";
    public const string ReleaseArg = "--release-killswitch";

    /// <summary>Set when Windows is shutting down: exiting then keeps the block (no leak during reboot).</summary>
    public static volatile bool KeepOnExit;

    /// <summary>Firewall profile names as PowerShell's NetSecurity module reports them.</summary>
    public static readonly string[] Profiles = ["Domain", "Private", "Public"];

    /// <summary>PowerShell that saves nothing and changes nothing; prints each profile as "Name|Enabled|DefaultOutboundAction".</summary>
    public const string QueryScript =
        "Get-NetFirewallProfile | ForEach-Object { \"$($_.Name)|$($_.Enabled)|$($_.DefaultOutboundAction)\" }";

    /// <summary>Script that allows gozar's paths and the tunnel, then blocks everything else outbound.</summary>
    public static string EngageScript(IEnumerable<string> programs)
    {
        static string Q(string s) => "'" + s.Replace("'", "''") + "'";
        var lines = new List<string>
        {
            "$ErrorActionPreference = 'Stop'",
            $"Remove-NetFirewallRule -Group {Q(RuleGroup)} -ErrorAction SilentlyContinue",
            // A fresh TUN adapter reaches Windows Firewall a moment after it appears ("interface not
            // found"), so the tunnel rule is retried for up to 15 s before giving up.
            "$ok = $false",
            $"for ($i = 0; $i -lt 30 -and -not $ok; $i++) {{ try {{ New-NetFirewallRule -Group {Q(RuleGroup)} -DisplayName {Q("gozar: tunnel")} -Direction Outbound -Action Allow -InterfaceAlias {Q(TunAlias)} -ErrorAction Stop | Out-Null; $ok = $true }} catch {{ Start-Sleep -Milliseconds 500 }} }}",
            "if (-not $ok) { throw 'tunnel adapter not available to Windows Firewall' }",
        };
        // Convenience rules (printers, router, DHCP): each on its own, so one Windows quirk cannot
        // stop the kill switch. Loopback is never filtered by Windows Firewall, so it needs no rule.
        foreach (var (name, args) in new[]
                 {
                     ("gozar: local network", "-RemoteAddress LocalSubnet"),
                     ("gozar: DHCP", "-Protocol UDP -LocalPort 68 -RemotePort 67"),
                     ("gozar: link-local", "-RemoteAddress fe80::/10"),
                 })
        {
            lines.Add($"try {{ New-NetFirewallRule -Group {Q(RuleGroup)} -DisplayName {Q(name)} -Direction Outbound -Action Allow {args} | Out-Null }} catch {{ Write-Output ('optional rule skipped: ' + $_.Exception.Message) }}");
        }
        var i = 0;
        foreach (var p in programs.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            lines.Add($"New-NetFirewallRule -Group {Q(RuleGroup)} -DisplayName {Q($"gozar: program {++i}")} -Direction Outbound -Action Allow -Program {Q(p)} | Out-Null");
        }
        lines.Add("Set-NetFirewallProfile -Profile Domain,Private,Public -DefaultOutboundAction Block");
        lines.Add("'ok'");
        return string.Join("\n", lines);
    }

    /// <summary>Script that removes gozar's rules and restores each profile's saved outbound action.</summary>
    public static string ReleaseScript(IReadOnlyDictionary<string, string>? saved)
    {
        var lines = new List<string> { $"Remove-NetFirewallRule -Group '{RuleGroup}' -ErrorAction SilentlyContinue" };
        foreach (var profile in Profiles)
        {
            // Only values Windows itself uses are written back; anything unknown falls back to Windows' default (Allow).
            var action = saved != null && saved.TryGetValue(profile, out var a) && a is "Allow" or "Block" or "NotConfigured" ? a : "Allow";
            lines.Add($"Set-NetFirewallProfile -Profile {profile} -DefaultOutboundAction {action}");
        }
        lines.Add("'ok'");
        return string.Join("\n", lines);
    }

    /// <summary>Parses <see cref="QueryScript"/> output into (profile → outbound action) and whether every profile is enabled.</summary>
    public static (Dictionary<string, string> Actions, bool AllEnabled) ParseQuery(string output)
    {
        var actions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var allEnabled = true;
        var seen = 0;
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split('|');
            if (parts.Length != 3 || !Profiles.Contains(parts[0], StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }
            seen++;
            actions[parts[0]] = parts[2];
            allEnabled &= parts[1].Equals("True", StringComparison.OrdinalIgnoreCase);
        }
        return (actions, allEnabled && seen == Profiles.Length);
    }

    public enum Result { Engaged, Released, NotAdmin, FirewallOff, Failed }

    /// <summary>Turns the block on. Saves the previous outbound actions once (a re-engage keeps the first snapshot).</summary>
    public static async Task<Result> EngageAsync(GozarSettings settings, IEnumerable<string> programs)
    {
        if (!Utils.IsAdministrator())
        {
            return Result.NotAdmin;
        }
        // WFP (Windows Filtering Platform): Windows Firewall's default block was bypassed by Windows'
        // own allow rules (DNS client, Edge WebView) in the VM leak test. The TUN permit needs the
        // adapter, so wait for it; without it the block still goes in (nothing leaks, tunnel blocked).
        for (var i = 0; i < 40 && !Utils.ContainsInterfaceName(TunAlias); i++)
        {
            await Task.Delay(500);
        }
        try
        {
            await CleanupLegacyFirewallAsync(settings);
            // Off the UI thread: filter setup and resetting old connections can take a few seconds.
            var tun = Utils.ContainsInterfaceName(TunAlias) ? TunAlias : null;
            var list = programs.ToList();
            await Task.Run(() => WfpKillSwitch.Engage(list, tun));
        }
        catch (Exception ex)
        {
            Logging.SaveLog("KillSwitch WFP engage", ex);
            return Result.Failed;
        }
        settings.KillSwitchEngaged = true;
        settings.Save();
        return Result.Engaged;
    }

    /// <summary>Removes the block (WFP filters, plus any Windows Firewall rules from earlier builds).</summary>
    public static async Task<Result> ReleaseAsync(GozarSettings settings)
    {
        if (!Utils.IsAdministrator())
        {
            return settings.KillSwitchEngaged || settings.KillSwitchSaved != null ? Result.NotAdmin : Result.Released;
        }
        try
        {
            await Task.Run(WfpKillSwitch.Release);
            await CleanupLegacyFirewallAsync(settings);
        }
        catch (Exception ex)
        {
            Logging.SaveLog("KillSwitch WFP release", ex);
            return Result.Failed;
        }
        settings.KillSwitchEngaged = false;
        settings.Save();
        return Result.Released;
    }

    /// <summary>Undoes the Windows Firewall kill switch of earlier 0.2.0 builds (rules + saved default actions).</summary>
    private static async Task CleanupLegacyFirewallAsync(GozarSettings settings)
    {
        if (settings.KillSwitchSaved == null)
        {
            return;
        }
        if ((await RunAsync(ReleaseScript(settings.KillSwitchSaved)))?.Contains("ok") == true)
        {
            settings.KillSwitchSaved = null;
            settings.Save();
        }
    }

    /// <summary>gozar's own executables that must reach the internet directly.</summary>
    public static List<string> OwnPrograms()
    {
        var bin = Utils.GetBinPath("");
        return
        [
            Environment.ProcessPath ?? Utils.GetExePath(),
            Path.Combine(bin, "xray", "xray.exe"),
            Path.Combine(bin, "sing_box", "sing-box.exe"),
        ];
    }

    private static async Task<string?> RunAsync(string script)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand",
                         Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script)) })
            {
                psi.ArgumentList.Add(a);
            }
            using var p = System.Diagnostics.Process.Start(psi);
            if (p == null)
            {
                return null;
            }
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var outputTask = p.StandardOutput.ReadToEndAsync(cts.Token);
            var errorTask = p.StandardError.ReadToEndAsync(cts.Token);
            await p.WaitForExitAsync(cts.Token);
            var output = await outputTask;
            var error = await errorTask;
            if (p.ExitCode != 0 || output.Contains("optional rule skipped"))
            {
                // Firewall messages contain no addresses or secrets; they say which rule Windows refused.
                Logging.SaveLog($"KillSwitch powershell exit={p.ExitCode}: {output.Trim()} {error.Trim()}");
            }
            return p.ExitCode == 0 ? output : null;
        }
        catch (Exception ex)
        {
            Logging.SaveLog("KillSwitch", ex);
            return null;
        }
    }

    /// <summary>For logs/tests: the saved snapshot as compact JSON.</summary>
    public static string Describe(IReadOnlyDictionary<string, string>? saved) => JsonSerializer.Serialize(saved);
}
