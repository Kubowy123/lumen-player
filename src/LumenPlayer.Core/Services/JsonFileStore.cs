using System.Text.Json;
using System.Text.Json.Serialization;

namespace LumenPlayer.Core.Services;

internal static class JsonFileStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static T Load<T>(string path, T fallback, IAppLogger? logger = null) where T : class
    {
        try
        {
            if (!File.Exists(path))
            {
                return fallback;
            }

            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<T>(json, Options) ?? fallback;
        }
        catch (Exception ex)
        {
            logger?.Error($"Nie udało się wczytać pliku {Path.GetFileName(path)}.", ex);
            return fallback;
        }
    }

    public static void Save<T>(string path, T value, IAppLogger? logger = null)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var json = JsonSerializer.Serialize(value, Options);
            var temp = path + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex)
        {
            logger?.Error($"Nie udało się zapisać pliku {Path.GetFileName(path)}.", ex);
        }
    }
}
