using Microsoft.Win32;
using ServiceLib.Handler.SysProxy;

namespace ServiceLib.Gozar;

/// <summary>
/// The user's Windows proxy settings before gozar changed them. Upstream v2rayN only clears the
/// proxy on disconnect/exit; gozar puts back what the user had (e.g. another client's proxy).
/// </summary>
public sealed record ProxySnapshot(bool Enabled, string? Server, string? Override, string? AutoConfigUrl)
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";

    /// <summary>Reads the current per-user settings. A proxy that already points at gozar counts as none.</summary>
    [SupportedOSPlatform("windows")]
    public static ProxySnapshot Capture(int gozarPort)
    {
        using var k = Registry.CurrentUser.OpenSubKey(Key);
        var enabled = k?.GetValue("ProxyEnable") is int e && e == 1;
        var server = k?.GetValue("ProxyServer") as string;
        var pac = k?.GetValue("AutoConfigURL") as string;
        if (IsSelf(server, gozarPort))
        {
            // Left over from gozar itself (e.g. after a crash): treat as "no proxy".
            enabled = false;
            server = null;
        }
        if (IsSelfPac(pac))
        {
            pac = null;
        }
        return new ProxySnapshot(enabled, server, k?.GetValue("ProxyOverride") as string, pac);
    }

    public static bool IsSelf(string? server, int gozarPort) =>
        server is not null && gozarPort > 0 &&
        (server.Contains($"{Global.Loopback}:{gozarPort}", StringComparison.OrdinalIgnoreCase) ||
         server.Contains($"localhost:{gozarPort}", StringComparison.OrdinalIgnoreCase));

    /// <summary>gozar's own PAC address (http://127.0.0.1:{pac port}/pac?t=…).</summary>
    public static bool IsSelfPac(string? pac)
    {
        var pacPort = AppManager.Instance.GetLocalPort(EInboundProtocol.pac);
        return pac is not null && pacPort > 0 &&
               pac.StartsWith($"{Global.HttpProtocol}{Global.Loopback}:{pacPort}/pac", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Owner decision (option A): every way of turning the system proxy on — gozar's Connect or the
    /// tray's "Set system proxy"/"PAC" — first remembers the user's settings, once.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static void RememberBeforeChange(int gozarPort)
    {
        var gz = GozarSettings.Load();
        if (gz.SavedProxy is not null)
        {
            return;
        }
        gz.SavedProxy = Capture(gozarPort);
        gz.Save();
    }

    /// <summary>
    /// Every way of turning it off — Disconnect, the tray's "Clear system proxy", or exit — puts the
    /// remembered settings back. Returns false when nothing was remembered (caller just clears).
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static bool RestoreRemembered()
    {
        var gz = GozarSettings.Load();
        if (gz.SavedProxy is not { } saved)
        {
            return false;
        }
        saved.Restore();
        gz.SavedProxy = null;
        gz.Save();
        return true;
    }

    /// <summary>Applies the snapshot through the same WinINet API upstream uses (notifies running apps).</summary>
    [SupportedOSPlatform("windows")]
    public void Restore()
    {
        if (AutoConfigUrl.IsNotEmpty())
        {
            ProxySettingWindows.SetProxy(AutoConfigUrl, Override, 4);
        }
        else if (Enabled && Server.IsNotEmpty())
        {
            ProxySettingWindows.SetProxy(Server, Override, 2);
        }
        else
        {
            ProxySettingWindows.UnsetProxy();
            // Put back the (disabled) address text too, so the settings look exactly as before.
            using var k = Registry.CurrentUser.OpenSubKey(Key, writable: true);
            if (k is not null)
            {
                if (Server.IsNotEmpty())
                {
                    k.SetValue("ProxyServer", Server);
                }
                else
                {
                    k.DeleteValue("ProxyServer", throwOnMissingValue: false);
                }
            }
        }
    }
}
