using System.Windows;
using System.Windows.Media;
using LumenPlayer.Core.Localization;
using LumenPlayer.Core.Models;

namespace LumenPlayer.App.Infrastructure;

/// <summary>Motyw kolorystyczny interfejsu (paleta tła, powierzchni i obramowań).</summary>
public sealed class ThemeOption
{
    public ThemeOption(
        string key,
        string display,
        string description,
        string background,
        string elevated,
        string surface,
        string surfaceAlt,
        string surfaceHover,
        string border,
        string borderStrong)
    {
        Key = key;
        Display = display;
        Description = description;
        Background = background;
        BackgroundElevated = elevated;
        Surface = surface;
        SurfaceAlt = surfaceAlt;
        SurfaceHover = surfaceHover;
        Border = border;
        BorderStrong = borderStrong;
    }

    public string Key { get; }
    public string Display { get; }
    public string Description { get; }
    public string DisplayLocalized => LocalizationService.Instance.T(Display);
    public string DescriptionLocalized => LocalizationService.Instance.T(Description);
    public string Background { get; }
    public string BackgroundElevated { get; }
    public string Surface { get; }
    public string SurfaceAlt { get; }
    public string SurfaceHover { get; }
    public string Border { get; }
    public string BorderStrong { get; }

    public SolidColorBrush BackgroundBrush => CreateBrush(Background);
    public SolidColorBrush SurfaceBrush => CreateBrush(Surface);
    public SolidColorBrush BorderBrushSample => CreateBrush(BorderStrong);

    public override string ToString() => Display;

    private static SolidColorBrush CreateBrush(string hex)
    {
        var brush = new SolidColorBrush(ParseColor(hex, Colors.Black));
        brush.Freeze();
        return brush;
    }

    private static Color ParseColor(string hex, Color fallback)
    {
        try
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }
        catch
        {
            return fallback;
        }
    }
}

public static class ThemeCatalog
{
    public static IReadOnlyList<ThemeOption> All { get; } =
    [
        new("default", "Domyślny (granat)", "Chłodny, ciemny motyw z delikatnym granatowym tłem.",
            "#0C0F14", "#11161D", "#161C24", "#1B2430", "#233040", "#26313D", "#35434F"),
        new("oled", "Głęboka czerń", "Idealny do ekranów OLED — tło całkowicie czarne.",
            "#000000", "#050607", "#0A0C0E", "#101316", "#181C20", "#22272C", "#333A41"),
        new("graphite", "Grafit", "Neutralny grafit bez niebieskiego odcienia.",
            "#101113", "#16181B", "#1C1F23", "#24282D", "#2D3239", "#363C44", "#4A525C"),
        new("navy", "Granat", "Głęboki granat z wyraźnym kontrastem paneli.",
            "#080E1C", "#0C1426", "#111C33", "#172441", "#1F3056", "#25375C", "#324A78"),
        new("forest", "Leśny", "Ciemna zieleń dla spokojniejszego wieczornego odtwarzania.",
            "#07110D", "#0A1812", "#0F2219", "#152E22", "#1C3B2C", "#244A37", "#2F5F47")
    ];

    public static ThemeOption Resolve(string? key) =>
        All.FirstOrDefault(option => string.Equals(option.Key, key, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}

/// <summary>
/// Nakłada wygląd (motyw, akcent, promienie) na zasoby aplikacji. Paleta jest
/// podpięta przez DynamicResource, więc zmiany działają od razu, bez restartu.
/// </summary>
public static class ThemeService
{
    public const string DefaultAccent = "#FFB454";

    public static void Apply(AppSettings settings) =>
        Apply(
            settings.AppearanceTheme,
            settings.AccentColor,
            settings.AccentSoftPercent,
            settings.UiCornerRadius,
            settings.UiFontFamily,
            settings.UiFontSize,
            settings.UiFontBold,
            settings.UiFontItalic,
            settings.UiIconBold,
            settings.UiIconItalic);

    public static void Apply(ThemeOption theme, string? accent, int softPercent, double cornerRadius) =>
        Apply(theme.Key, accent, softPercent, cornerRadius, null, 13, false, false);

    public static void Apply(
        ThemeOption theme,
        string? accent,
        int softPercent,
        double cornerRadius,
        string? fontFamily,
        double fontSize,
        bool bold,
        bool italic,
        bool iconBold = false,
        bool iconItalic = false) =>
        Apply(theme.Key, accent, softPercent, cornerRadius, fontFamily, fontSize, bold, italic, iconBold, iconItalic);

    public static void Apply(
        string? themeKey,
        string? accent,
        int softPercent,
        double cornerRadius,
        string? fontFamily = null,
        double fontSize = 13,
        bool bold = false,
        bool italic = false,
        bool iconBold = false,
        bool iconItalic = false)
    {
        var app = Application.Current;
        if (app is null) return;
        if (!app.Dispatcher.CheckAccess())
        {
            app.Dispatcher.Invoke(() =>
                Apply(themeKey, accent, softPercent, cornerRadius, fontFamily, fontSize, bold, italic, iconBold, iconItalic));
            return;
        }

        var theme = ThemeCatalog.Resolve(themeKey);
        SetBrush(app, "App.Background", theme.Background);
        SetBrush(app, "App.BackgroundElevated", theme.BackgroundElevated);
        SetBrush(app, "App.Surface", theme.Surface);
        SetBrush(app, "App.SurfaceAlt", theme.SurfaceAlt);
        SetBrush(app, "App.SurfaceHover", theme.SurfaceHover);
        SetBrush(app, "App.Border", theme.Border);
        SetBrush(app, "App.BorderStrong", theme.BorderStrong);
        SetBrush(app, "App.Video", "#000000");

        var accentColor = ParseColor(accent, ParseColor(DefaultAccent, Color.FromRgb(0xFF, 0xB4, 0x54)));
        var alpha = (byte)Math.Clamp(softPercent * 255 / 100, 8, 160);
        SetBrush(app, "App.Accent", accentColor);
        SetBrush(app, "App.AccentHover", Lighten(accentColor, 0.16));
        SetBrush(app, "App.AccentPressed", Darken(accentColor, 0.10));
        SetBrush(app, "App.AccentSoft", WithAlpha(accentColor, alpha));
        SetBrush(app, "App.AccentSoftStrong", WithAlpha(accentColor, (byte)Math.Min(255, alpha * 2)));
        SetBrush(app, "App.Selection", WithAlpha(accentColor, (byte)Math.Min(255, alpha * 2.2)));

        var corner = Math.Clamp(cornerRadius, 0, 18);
        app.Resources["App.ControlCornerRadius"] = new CornerRadius(corner);
        app.Resources["App.CardCornerRadius"] = new CornerRadius(Math.Min(18, corner + 2));

        ApplyFont(app, fontFamily, fontSize, bold, italic, iconBold, iconItalic);
    }

    private static void ApplyFont(
        Application app,
        string? fontFamily,
        double fontSize,
        bool bold,
        bool italic,
        bool iconBold,
        bool iconItalic)
    {
        var familyName = NormalizeFontFamily(fontFamily);
        var size = Math.Clamp(fontSize, 10, 18);
        var scale = size / 13.0;

        FontFamily family;
        try
        {
            family = new FontFamily(familyName);
        }
        catch
        {
            familyName = "Segoe UI";
            family = new FontFamily(familyName);
        }

        app.Resources["App.FontFamily"] = family;
        app.Resources["App.FontFamilyName"] = familyName;
        app.Resources["App.FontSize"] = size;
        app.Resources["App.FontSizeSmall"] = Math.Round(11 * scale, 1);
        app.Resources["App.FontSizeBodySmall"] = Math.Round(12 * scale, 1);
        app.Resources["App.FontSizeControl"] = Math.Round(12.5 * scale, 1);
        app.Resources["App.FontSizeLarge"] = Math.Round(15 * scale, 1);
        app.Resources["App.FontSizeTitle"] = Math.Round(16 * scale, 1);
        app.Resources["App.FontSizeHeading"] = Math.Round(18 * scale, 1);
        app.Resources["App.FontWeight"] = bold ? FontWeights.Bold : FontWeights.Normal;
        app.Resources["App.FontStyle"] = italic ? FontStyles.Italic : FontStyles.Normal;

        // Ikony mają własny styl, aby kursywa/pogrubienie tekstu nie deformowały glifów.
        app.Resources["App.IconFontWeight"] = iconBold ? FontWeights.Bold : FontWeights.Normal;
        app.Resources["App.IconFontStyle"] = iconItalic ? FontStyles.Italic : FontStyles.Normal;
    }

    public static string NormalizeFontFamily(string? family)
    {
        if (string.IsNullOrWhiteSpace(family)) return "Segoe UI";
        var value = family.Trim();
        if (value.Length > 120) value = value[..120];
        return value;
    }

    public static bool TryParseHex(string? text, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var value = text.Trim();
        if (!value.StartsWith('#')) value = "#" + value;
        if (value.Length is not (7 or 9)) return false;

        try
        {
            color = (Color)ColorConverter.ConvertFromString(value);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string NormalizeAccent(string? text)
    {
        if (!TryParseHex(text, out var color)) return DefaultAccent;
        return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    public static Color ParseColor(string? text, Color fallback) =>
        TryParseHex(text, out var color) ? color : fallback;

    public static SolidColorBrush CreateBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static void SetBrush(Application app, string key, string colorHex) =>
        SetBrush(app, key, ParseColor(colorHex, Colors.Black));

    private static void SetBrush(Application app, string key, Color color) =>
        app.Resources[key] = CreateBrush(color);

    private static Color WithAlpha(Color color, byte alpha) =>
        Color.FromArgb(alpha, color.R, color.G, color.B);

    private static Color Lighten(Color color, double amount) => Color.FromRgb(
        (byte)Math.Clamp(color.R + 255 * amount, 0, 255),
        (byte)Math.Clamp(color.G + 255 * amount, 0, 255),
        (byte)Math.Clamp(color.B + 255 * amount, 0, 255));

    private static Color Darken(Color color, double amount) => Color.FromRgb(
        (byte)Math.Clamp(color.R - 255 * amount, 0, 255),
        (byte)Math.Clamp(color.G - 255 * amount, 0, 255),
        (byte)Math.Clamp(color.B - 255 * amount, 0, 255));
}
