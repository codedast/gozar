namespace ServiceLib.Gozar;

/// <summary>
/// The two routing choices gozar offers (owner decision): Iranian sites direct, or everything
/// through the server. Rules use only bundled geo data (geosite/geoip .dat for Xray,
/// geoip-ir/geosite-category-ir .srs for sing-box TUN), so nothing is downloaded at runtime.
/// </summary>
public static class GozarRouting
{
    public const string IranDirectRemarks = "gozar: Iran direct";
    public const string GlobalRemarks = "gozar: all through server";

    // QUIC is blocked like upstream so browsers fall back to TCP through the tunnel.
    private const string CommonHead = """
        { "remarks": "block QUIC", "outboundTag": "block", "port": "443", "network": "udp" },
        { "remarks": "LAN direct", "outboundTag": "direct", "ip": ["geoip:private"] },
        { "remarks": "LAN domains direct", "outboundTag": "direct", "domain": ["geosite:private"] },
        """;

    private const string FinalProxy = """{ "remarks": "everything else via server", "port": "0-65535", "outboundTag": "proxy" }""";

    public static readonly string IranDirectRules = "[" + CommonHead + """
        { "remarks": "Iranian domains direct", "outboundTag": "direct", "domain": ["geosite:category-ir", "regexp:\\.ir$"] },
        { "remarks": "Iranian IPs direct", "outboundTag": "direct", "ip": ["geoip:ir"] },
        """ + FinalProxy + "]";

    public static readonly string GlobalRules = "[" + CommonHead + FinalProxy + "]";

    /// <summary>Creates the gozar routing items if missing and activates the one matching <paramref name="iranDirect"/>.</summary>
    public static async Task ApplyAsync(Config config, bool iranDirect)
    {
        // At startup the tray (routing icon) reads/writes the same routing table at the same moment,
        // and SQLite then reports a write conflict. Retry a few times instead of failing startup.
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await ApplyOnceAsync(config, iranDirect);
                return;
            }
            catch (Exception ex) when (attempt < 4)
            {
                Logging.SaveLog("GozarRouting retry", ex);
                await Task.Delay(400 * attempt);
            }
        }
    }

    private static async Task ApplyOnceAsync(Config config, bool iranDirect)
    {
        var target = await EnsureAsync(iranDirect ? IranDirectRemarks : GlobalRemarks, iranDirect ? IranDirectRules : GlobalRules);
        await EnsureAsync(iranDirect ? GlobalRemarks : IranDirectRemarks, iranDirect ? GlobalRules : IranDirectRules);
        if (target is not null && !target.IsActive)
        {
            await ConfigHandler.SetDefaultRouting(config, target);
        }
    }

    private static async Task<RoutingItem?> EnsureAsync(string remarks, string rules)
    {
        var items = await AppManager.Instance.RoutingItems();
        var existing = items?.FirstOrDefault(t => t.Remarks == remarks);
        if (existing is not null)
        {
            return existing;
        }
        var item = new RoutingItem { Remarks = remarks, Url = string.Empty, Sort = (items?.Count ?? 0) + 1 };
        await ConfigHandler.AddBatchRoutingRules(item, rules);
        return (await AppManager.Instance.RoutingItems())?.FirstOrDefault(t => t.Remarks == remarks);
    }
}
