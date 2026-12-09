using System.Text.Json;

namespace LumenPlayer.Setup;

/// <summary>
/// Opcjonalny odczyt ustawień aplikacji (motyw, akcent, język), aby instalator
/// wyglądał jak aktualnie skonfigurowany Lumen Player. Brak pliku nie jest błędem.
/// </summary>
internal static class SetupSettings
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "LumenPlayer",
        "settings.json");

    public static string? GetString(string propertyName)
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return null;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(FilePath));
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty(propertyName, out var value) &&
                value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }
        catch
        {
            // Ustawienia aplikacji są opcjonalne — instalator działa bez nich.
        }

        return null;
    }
}
