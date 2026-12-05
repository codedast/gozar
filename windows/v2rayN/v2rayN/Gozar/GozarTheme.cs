using MaterialDesignColors;
using MaterialDesignColors.ColorManipulation;
using System.Windows.Media;
using MaterialDesignThemes.Wpf;
using Microsoft.Win32;
using ServiceLib.Gozar;

namespace v2rayN.Gozar;

/// <summary>
/// Brand palette (approved: emerald + bone light, deep forest dark). Applied as brushes on
/// the application resources so gozar windows and upstream MaterialDesign screens match.
/// </summary>
public static class GozarTheme
{
    private static readonly Dictionary<string, Color> Light = new()
    {
        ["Gz.Bg"] = C("#FAF8F0"),
        ["Gz.Surface"] = C("#FFFFFF"),
        ["Gz.SurfaceAlt"] = C("#F3F1E8"),
        ["Gz.OnSurface"] = C("#0E2A22"),
        ["Gz.Muted"] = C("#45524C"),
        ["Gz.Outline"] = C("#C9CFC8"),
        ["Gz.Brand"] = C("#00634B"),
        ["Gz.OnBrand"] = C("#FFFFFF"),
        ["Gz.BrandSoft"] = C("#CDEBDF"),
        ["Gz.Warn"] = C("#8A5A00"),
        ["Gz.Error"] = C("#B3261E"),
    };

    private static readonly Dictionary<string, Color> Dark = new()
    {
        ["Gz.Bg"] = C("#0B1A15"),
        ["Gz.Surface"] = C("#12241D"),
        ["Gz.SurfaceAlt"] = C("#1B3129"),
        ["Gz.OnSurface"] = C("#DDE8E2"),
        ["Gz.Muted"] = C("#B7C6BE"),
        ["Gz.Outline"] = C("#34453E"),
        ["Gz.Brand"] = C("#6FD8B0"),
        ["Gz.OnBrand"] = C("#00382A"),
        ["Gz.BrandSoft"] = C("#223B32"),
        ["Gz.Warn"] = C("#F1BF6A"),
        ["Gz.Error"] = C("#F2B8B5"),
    };

    public static bool IsDark { get; private set; }

    public static void Apply(GozarThemeMode mode)
    {
        IsDark = mode switch
        {
            GozarThemeMode.Dark => true,
            GozarThemeMode.Light => false,
            _ => SystemUsesDarkTheme(),
        };
        var palette = IsDark ? Dark : Light;
        var res = Application.Current.Resources;
        foreach (var (key, color) in palette)
        {
            res[key] = new SolidColorBrush(color);
        }

        // Keep upstream MaterialDesign screens in the same palette.
        var helper = new PaletteHelper();
        var theme = helper.GetTheme();
        theme.SetBaseTheme(IsDark ? BaseTheme.Dark : BaseTheme.Light);
        var brand = palette["Gz.Brand"];
        theme.PrimaryLight = new ColorPair(brand.Lighten());
        theme.PrimaryMid = new ColorPair(brand);
        theme.PrimaryDark = new ColorPair(brand.Darken());
        helper.SetTheme(theme);
    }

    private static bool SystemUsesDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or IOException)
        {
            return false;
        }
    }

    private static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
}
