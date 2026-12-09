using System.Globalization;

namespace LumenPlayer.Setup;

internal enum SetupLanguage
{
    Polish,
    English
}

/// <summary>
/// Dwujęzyczne teksty instalatora. Każde wywołanie podaje wersję polską i
/// angielską, dzięki czemu przełączanie języka działa natychmiast i nie wymaga
/// zewnętrznych plików zasobów.
/// </summary>
internal static class SetupText
{
    private static SetupLanguage _language = DetectLanguage();

    public static SetupLanguage Language
    {
        get => _language;
        set => _language = value;
    }

    public static string T(string polish, string english) =>
        _language == SetupLanguage.English ? english : polish;

    private static SetupLanguage DetectLanguage()
    {
        // Najpierw język wybrany w aplikacji, potem język systemu Windows.
        var stored = SetupSettings.GetString("uiLanguage");
        if (string.Equals(stored, "pl", StringComparison.OrdinalIgnoreCase))
        {
            return SetupLanguage.Polish;
        }

        if (string.Equals(stored, "en", StringComparison.OrdinalIgnoreCase))
        {
            return SetupLanguage.English;
        }

        var system = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return string.Equals(system, "pl", StringComparison.OrdinalIgnoreCase)
            ? SetupLanguage.Polish
            : SetupLanguage.English;
    }
}
