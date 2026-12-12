using System.Globalization;

namespace ServiceLib.Gozar;

/// <summary>
/// Automatic server choice, same rules as Android (docs/DECISIONS.md). Candidates are ranked by
/// the core's real-delay test through each server, never by TCP ping alone.
/// </summary>
public static class AutoSelect
{
    public static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan MinSwitchInterval = TimeSpan.FromMinutes(10);
    public const double RelImprovement = 0.7;
    public const int AbsImprovementMs = 150;

    /// <summary>Lowest positive delay; ties keep the given order. Null when nothing works.</summary>
    public static string? Best(IReadOnlyDictionary<string, int> results, IEnumerable<string> order)
    {
        string? best = null;
        var bestDelay = int.MaxValue;
        foreach (var id in order)
        {
            if (results.TryGetValue(id, out var d) && d > 0 && d < bestDelay)
            {
                best = id;
                bestDelay = d;
            }
        }
        return best;
    }

    /// <param name="currentDelay">Delay through the running tunnel; null or &lt;= 0 means it failed.</param>
    public static bool ShouldSwitch(string? current, int? currentDelay, string? candidate, int? candidateDelay,
        DateTimeOffset lastSwitchAt, DateTimeOffset now)
    {
        if (candidate is null || candidateDelay is null or <= 0 || candidate == current)
        {
            return false;
        }
        if (currentDelay is null or <= 0)
        {
            return true;
        }
        if (now - lastSwitchAt < MinSwitchInterval)
        {
            return false;
        }
        return candidateDelay <= currentDelay * RelImprovement && currentDelay - candidateDelay >= AbsImprovementMs;
    }

    /// <summary>Parses a speed-test delay cell ("123", "-1", "Timeout", ...) into milliseconds.</summary>
    public static int? ParseDelay(string? text) =>
        int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var d) ? d : null;
}

public enum GozarThemeMode { System, Light, Dark }

public enum GozarConnectMode { SystemProxy, Tun }

/// <summary>gozar-only preferences, stored apart from upstream config to keep merges clean.</summary>
public sealed class GozarSettings
{
    public GozarThemeMode Theme { get; set; } = GozarThemeMode.System;
    /// <summary>Owner decision: the server menu defaults to "Auto".</summary>
    public bool AutoSelect { get; set; } = true;
    public bool GuideSeen { get; set; }
    public bool TechnicalMode { get; set; }
    /// <summary>Server list look: false = simple menu (gozar), true = v2rayN-style table.</summary>
    public bool ServerTable { get; set; }

    /// <summary>Servers gozar added with a clean IP (copies of a subscription server); removable as a group.</summary>
    public List<string> CleanIpServerIds { get; set; } = [];

    /// <summary>Clean IP finder: also search FOFA (more reliable source) and the country it searches.</summary>
    public bool CleanIpUseFofa { get; set; } = true;
    public string CleanIpCountry { get; set; } = "IR";
    /// <summary>The user's own FOFA key; empty = the built-in one. Never shown back in the UI.</summary>
    public string? CleanIpFofaKey { get; set; }

    /// <summary>Telegram helper route (tg-ws-proxy) on/off. Works without the VPN.</summary>
    public bool TelegramHelper { get; set; }

    /// <summary>Random per-install proxy secret (hex, 16 bytes) so other local apps cannot guess it.</summary>
    public string? TelegramSecret { get; set; }

    public int TelegramPort { get; set; } = TgWsProxy.DefaultPort;

    /// <summary>
    /// Extra Cloudflare Worker domains (relay/gozar-telegram-worker.js), tried after the built-in one.
    /// </summary>
    public List<string> TelegramWorkers { get; set; } = [];

    /// <summary>The owner's deployed Worker (relays only to Telegram IPs).</summary>
    public const string BuiltInTelegramWorker = "gozar-tg.nimbus-lark-7431.workers.dev";

    public List<string> AllTelegramWorkers() => [BuiltInTelegramWorker, .. TelegramWorkers.Where(w => w != BuiltInTelegramWorker)];

    /// <summary>The user's own Worker (first extra entry), or empty.</summary>
    public string CustomTelegramWorker => TelegramWorkers.FirstOrDefault(w => w != BuiltInTelegramWorker) ?? "";

    /// <summary>
    /// Turns what a user pastes ("name.workers.dev", "https://name.workers.dev/", "wss://host:8443/apiws")
    /// into "host" or "host:port". Returns null for anything that is not a plain host name.
    /// </summary>
    public static string? NormalizeWorker(string? input)
    {
        var s = (input ?? "").Trim();
        if (s.Length == 0)
        {
            return null;
        }
        if (!s.Contains("://", StringComparison.Ordinal))
        {
            s = "https://" + s;
        }
        if (!Uri.TryCreate(s, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("https" or "wss")
            || uri.HostNameType != UriHostNameType.Dns
            || !uri.Host.Contains('.', StringComparison.Ordinal)
            || uri.UserInfo.Length > 0)
        {
            return null;
        }
        var host = uri.Host.ToLowerInvariant();
        return uri.IsDefaultPort ? host : $"{host}:{uri.Port}";
    }

    /// <summary>Iranian sites go direct (not through the server). User choice; default on.</summary>
    public bool IranDirect { get; set; } = true;

    /// <summary>Null until the user picks a mode on first connect.</summary>
    public GozarConnectMode? ConnectMode { get; set; }

    /// <summary>Set before an elevation restart so TUN connects right after the admin relaunch.</summary>
    public bool ConnectAfterElevation { get; set; }

    /// <summary>Connect automatically when gozar starts (set on a successful connect, cleared on Disconnect).</summary>
    public bool ReconnectOnStart { get; set; }

    /// <summary>Renewal reminders already shown, per subscription id (event keys from AccountAlerts).</summary>
    public Dictionary<string, List<string>> AlertsSent { get; set; } = [];

    public DateTimeOffset LastAutoSwitchAt { get; set; }

    /// <summary>User's proxy settings captured before gozar enabled its system proxy; restored on disconnect/exit.</summary>
    public ProxySnapshot? SavedProxy { get; set; }

    /// <summary>Kill switch in TUN mode (owner: very important, keeps the real IP hidden). Default on.</summary>
    public bool KillSwitch { get; set; } = true;

    /// <summary>The firewall block is currently in place (survives a crash so it can be released later).</summary>
    public bool KillSwitchEngaged { get; set; }

    /// <summary>Each firewall profile's outbound action before gozar changed it.</summary>
    public Dictionary<string, string>? KillSwitchSaved { get; set; }

    private static string FilePath => Utils.GetConfigPath("gozar_settings.json");

    private static GozarSettings? _shared;
    private static readonly object _lock = new();

    /// <summary>One shared instance per process, so saves from different places never overwrite each other.</summary>
    public static GozarSettings Load()
    {
        lock (_lock)
        {
            return _shared ??= Read();
        }
    }

    /// <summary>Reads the file again (after another gozar process, e.g. an elevated helper, changed it).</summary>
    public static GozarSettings Reread()
    {
        lock (_lock)
        {
            _shared = Read();
            return _shared;
        }
    }

    private static GozarSettings Read()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return JsonSerializer.Deserialize<GozarSettings>(File.ReadAllText(FilePath)) ?? new();
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            Logging.SaveLog("GozarSettings", ex);
        }
        return new();
    }

    public void Save()
    {
        try
        {
            lock (_lock)
            {
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
            }
        }
        catch (IOException ex)
        {
            Logging.SaveLog("GozarSettings", ex);
        }
    }
}

/// <summary>Validation for the user-editable local proxy port.</summary>
public static class LocalPortRules
{
    /// <summary>1024–65535: no privileged ports; gozar's other internal ports are picked automatically.</summary>
    public static bool IsAllowed(int port) => port is >= 1024 and <= 65535;

    /// <summary>True when nothing is listening on 127.0.0.1:port.</summary>
    public static bool IsFree(int port)
    {
        try
        {
            var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            listener.Stop();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}

/// <summary>Product rules for the gozar build. Client-side only; a modified build can bypass them.</summary>
public static class GozarPolicy
{
    // static readonly rather than const so gated upstream code is not flagged unreachable.
    public static readonly bool ConfigExportAllowed = false;
    public static readonly bool UpstreamLinksAllowed = false;

    public static string SubServerLockedMessage =>
        Thread.CurrentThread.CurrentUICulture.TwoLetterISOLanguageName == "fa"
            ? "سرورهای اشتراک قابل مشاهده یا ویرایش نیستند."
            : "Servers from a subscription cannot be viewed or edited.";
}
