using LumenPlayer.Core.Transcription;

namespace LumenPlayer.Core.Services;

public sealed class AppPaths
{
    public AppPaths(string rootDirectory, string defaultScreenshotDirectory)
    {
        RootDirectory = rootDirectory;
        DefaultScreenshotDirectory = defaultScreenshotDirectory;
    }

    public string RootDirectory { get; }
    public string DefaultScreenshotDirectory { get; }
    public string SettingsFile => Path.Combine(RootDirectory, "settings.json");
    public string HistoryDatabase => Path.Combine(RootDirectory, "history.db");
    public string ScreenshotsIndex => Path.Combine(RootDirectory, "screenshots.json");
    public string AudioTracksFile => Path.Combine(RootDirectory, "audio-tracks.json");
    public string CurrentPlaylistFile => Path.Combine(RootDirectory, "current-playlist.json");
    public string PlaylistsDirectory => Path.Combine(RootDirectory, "playlists");
    public string LogsDirectory => Path.Combine(RootDirectory, "logs");
    public string MpvConfigDirectory => Path.Combine(RootDirectory, "mpv");
    public string ModelsDirectory => Path.Combine(RootDirectory, "models");

    /// <summary>Modele dołączone do instalacji (obok LumenPlayer.exe), tylko do odczytu.</summary>
    public string BundledModelsDirectory => Path.Combine(AppContext.BaseDirectory, "models");
    public string TranscriptionDirectory => Path.Combine(RootDirectory, "transcription");

    /// <summary>Katalog modeli whisper (uwzględnia niestandardową lokalizację z ustawień).</summary>
    public string ResolveModelsDirectory(string? configuredDirectory) =>
        TranscriptionModelCatalog.ResolveDirectory(configuredDirectory, ModelsDirectory);

    public static AppPaths CreateDefault()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        return new AppPaths(
            Path.Combine(appData, "LumenPlayer"),
            Path.Combine(pictures, "Lumen Player"));
    }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(RootDirectory);
        Directory.CreateDirectory(PlaylistsDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(MpvConfigDirectory);
        Directory.CreateDirectory(ModelsDirectory);
        Directory.CreateDirectory(TranscriptionDirectory);
        Directory.CreateDirectory(DefaultScreenshotDirectory);
    }
}
