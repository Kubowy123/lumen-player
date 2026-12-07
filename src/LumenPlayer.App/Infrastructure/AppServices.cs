using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;
using LumenPlayer.Engine.Mpv;

namespace LumenPlayer.App.Infrastructure;

/// <summary>Kompozycja usług aplikacji — jedno miejsce tworzenia zależności.</summary>
public sealed class AppServices : IDisposable
{
    private AppServices(
        AppPaths paths,
        IAppLogger logger,
        JsonSettingsService settings,
        SqliteHistoryService history,
        ScreenshotStore screenshots,
        AudioTrackConfigStore audioTracks,
        CurrentPlaylistStore playlistStore,
        PlaylistLibraryService playlistLibrary,
        UpdateService updates,
        string? mpvPath)
    {
        Paths = paths;
        Logger = logger;
        SettingsService = settings;
        History = history;
        Screenshots = screenshots;
        AudioTracks = audioTracks;
        PlaylistStore = playlistStore;
        PlaylistLibrary = playlistLibrary;
        Updates = updates;
        MpvPath = mpvPath;
    }

    public AppPaths Paths { get; }
    public IAppLogger Logger { get; }
    public JsonSettingsService SettingsService { get; }
    public AppSettings Settings => SettingsService.Settings;
    public SqliteHistoryService History { get; }
    public ScreenshotStore Screenshots { get; }
    public AudioTrackConfigStore AudioTracks { get; }
    public CurrentPlaylistStore PlaylistStore { get; }
    public PlaylistLibraryService PlaylistLibrary { get; }
    public UpdateService Updates { get; }
    public string? MpvPath { get; }

    public static AppServices Create()
    {
        var paths = AppPaths.CreateDefault();
        paths.EnsureCreated();

        var logger = new FileLogger(paths.LogsDirectory, "app");
        logger.Info("Uruchamianie Lumen Player.");

        var settings = new JsonSettingsService(
            paths.SettingsFile,
            paths.DefaultScreenshotDirectory,
            logger);
        settings.Load();
        paths.EnsureCreated();

        var mpvPath = MpvLocator.Find();
        if (mpvPath is null)
        {
            logger.Error(
                "Nie znaleziono mpv.exe. Umieść plik w folderze 'mpv' obok aplikacji lub uruchom scripts/fetch-mpv.ps1.");
        }
        else
        {
            logger.Info($"Używany silnik mpv: {mpvPath}");
        }

        return new AppServices(
            paths,
            logger,
            settings,
            new SqliteHistoryService(paths.HistoryDatabase, logger),
            new ScreenshotStore(paths.ScreenshotsIndex, logger),
            new AudioTrackConfigStore(paths.AudioTracksFile, logger),
            new CurrentPlaylistStore(paths.CurrentPlaylistFile, logger),
            new PlaylistLibraryService(paths.PlaylistsDirectory, logger),
            new UpdateService(AppVersion.Parse(AppInfo.Version), logger),
            mpvPath);
    }

    public void SaveSettings()
    {
        try
        {
            SettingsService.Save();
        }
        catch (Exception ex)
        {
            Logger.Error("Nie udało się zapisać ustawień.", ex);
        }
    }

    public void Dispose()
    {
        try
        {
            SaveSettings();
        }
        finally
        {
            History.Dispose();
            Updates.Dispose();
            (Logger as IDisposable)?.Dispose();
        }
    }
}
