using System.Text.Json;
using System.Text.Json.Serialization;
using LumenPlayer.Core.Models;

namespace LumenPlayer.Core.Services;

public interface ISettingsService
{
    AppSettings Settings { get; }
    void Load();
    void Save();
}

public sealed class JsonSettingsService : ISettingsService
{
    private readonly string _settingsPath;
    private readonly string _defaultScreenshotDirectory;
    private readonly IAppLogger _logger;
    private readonly object _sync = new();

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Converters = { new JsonStringEnumConverter() }
    };

    public JsonSettingsService(
        string settingsPath,
        string defaultScreenshotDirectory,
        IAppLogger logger)
    {
        _settingsPath = settingsPath;
        _defaultScreenshotDirectory = defaultScreenshotDirectory;
        _logger = logger;
    }

    public AppSettings Settings { get; private set; } = new();

    public void Load()
    {
        try
        {
            if (!File.Exists(_settingsPath))
            {
                Settings = CreateDefaults();
                Save();
                return;
            }

            var json = File.ReadAllText(_settingsPath);
            var loaded = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions);
            Settings = Normalize(loaded ?? CreateDefaults());
            _logger.Info("Wczytano ustawienia aplikacji.");
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się wczytać ustawień. Używam wartości domyślnych.", ex);
            TryBackupBrokenSettings();
            Settings = CreateDefaults();
        }
    }

    public void Save()
    {
        lock (_sync)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
                var json = JsonSerializer.Serialize(Settings, SerializerOptions);
                var tempPath = _settingsPath + ".tmp";
                File.WriteAllText(tempPath, json);
                File.Move(tempPath, _settingsPath, overwrite: true);
            }
            catch (Exception ex)
            {
                _logger.Error("Nie udało się zapisać ustawień.", ex);
            }
        }
    }

    private AppSettings CreateDefaults()
    {
        var settings = new AppSettings
        {
            ScreenshotDirectory = _defaultScreenshotDirectory,
            Shortcuts = ShortcutActions.CreateDefaults()
        };
        return Normalize(settings);
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        // Wersja 2: Lumen nie wczytuje automatycznie playlisty ani ostatniego
        // materiału przy starcie — dopiero po ręcznym wczytaniu playlisty.
        if (settings.SchemaVersion < 2)
        {
            settings.RestorePlaylistOnStart = false;
            settings.SchemaVersion = 2;
        }

        settings.Shortcuts ??= [];
        foreach (var (id, gesture) in ShortcutActions.CreateDefaults())
        {
            if (!settings.Shortcuts.ContainsKey(id))
            {
                settings.Shortcuts[id] = gesture;
            }
        }

        // Usuwamy wpisy nieistniejących akcji po aktualizacjach aplikacji.
        foreach (var key in settings.Shortcuts.Keys.Where(k => !ShortcutActions.ById.ContainsKey(k)).ToList())
        {
            settings.Shortcuts.Remove(key);
        }

        settings.EqFrequencies = NormalizeArray(settings.EqFrequencies, EqPresetLibrary.DefaultFrequencies.ToArray());
        settings.EqGains = NormalizeArray(settings.EqGains, EqPresetLibrary.CreateFlatGains());
        settings.Volume = Math.Clamp(settings.Volume, 0, 200);
        settings.Speed = Math.Clamp(settings.Speed, 0.25, 4.0);
        settings.CustomEqPresets ??= [];
        foreach (var preset in settings.CustomEqPresets)
        {
            preset.Frequencies = NormalizeArray(preset.Frequencies, EqPresetLibrary.DefaultFrequencies.ToArray());
            preset.Gains = NormalizeArray(preset.Gains, EqPresetLibrary.CreateFlatGains());
            preset.IsBuiltIn = false;
        }

        if (string.IsNullOrWhiteSpace(settings.ScreenshotDirectory))
        {
            settings.ScreenshotDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        }

        if (string.IsNullOrWhiteSpace(settings.UiFontFamily))
        {
            settings.UiFontFamily = "Segoe UI";
        }

        settings.UiFontFamily = settings.UiFontFamily.Trim();
        settings.UiFontSize = Math.Clamp(settings.UiFontSize, 10, 18);

        if (settings.WindowWidth < 900) settings.WindowWidth = 1360;
        if (settings.WindowHeight < 560) settings.WindowHeight = 820;
        return settings;
    }

    private static double[] NormalizeArray(double[]? values, double[] fallback)
    {
        var result = new double[EqPresetLibrary.BandCount];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = values is not null && i < values.Length ? values[i] : fallback[i];
        }
        return result;
    }

    private void TryBackupBrokenSettings()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                var backup = _settingsPath + $".broken-{DateTime.Now:yyyyMMdd-HHmmss}";
                File.Copy(_settingsPath, backup, overwrite: true);
                _logger.Warn($"Uszkodzone ustawienia zapisano jako {backup}");
            }
        }
        catch
        {
            // ignore
        }
    }
}
