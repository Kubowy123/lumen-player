using System.Windows.Input;
using System.Windows.Threading;
using LumenPlayer.App.Infrastructure;
using LumenPlayer.Core.Localization;
using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;
using LumenPlayer.Engine.Mpv;
using Microsoft.Win32;

namespace LumenPlayer.App.ViewModels;

public sealed partial class MainViewModel
{
    private readonly Dictionary<string, ShortcutGesture> _shortcuts = new(StringComparer.Ordinal);

    // ---------------- Komendy ----------------

    public ICommand OpenFileCommand { get; private set; } = null!;
    public ICommand AddFilesCommand { get; private set; } = null!;
    public ICommand AddFolderCommand { get; private set; } = null!;
    public ICommand OpenPlaylistCommand { get; private set; } = null!;
    public ICommand SavePlaylistCommand { get; private set; } = null!;
    public ICommand SavePlaylistToLibraryCommand { get; private set; } = null!;
    public ICommand RefreshPlaylistCommand { get; private set; } = null!;
    public ICommand ClearPlaylistCommand { get; private set; } = null!;
    public ICommand PlaySelectedCommand { get; private set; } = null!;
    public ICommand RemovePlaylistItemCommand { get; private set; } = null!;
    public ICommand MovePlaylistUpCommand { get; private set; } = null!;
    public ICommand MovePlaylistDownCommand { get; private set; } = null!;
    public ICommand PlayPauseCommand { get; private set; } = null!;
    public ICommand StopCommand { get; private set; } = null!;
    public ICommand NextCommand { get; private set; } = null!;
    public ICommand PreviousCommand { get; private set; } = null!;
    public ICommand SeekBackwardCommand { get; private set; } = null!;
    public ICommand SeekForwardCommand { get; private set; } = null!;
    public ICommand SeekBackwardLongCommand { get; private set; } = null!;
    public ICommand SeekForwardLongCommand { get; private set; } = null!;
    public ICommand VolumeUpCommand { get; private set; } = null!;
    public ICommand VolumeDownCommand { get; private set; } = null!;
    public ICommand ToggleMuteCommand { get; private set; } = null!;
    public ICommand SpeedUpCommand { get; private set; } = null!;
    public ICommand SpeedDownCommand { get; private set; } = null!;
    public ICommand SpeedResetCommand { get; private set; } = null!;
    public ICommand FrameNextCommand { get; private set; } = null!;
    public ICommand FrameBackCommand { get; private set; } = null!;
    public ICommand TakeScreenshotCommand { get; private set; } = null!;
    public ICommand FullscreenCommand { get; private set; } = null!;
    public ICommand MiniPlayerCommand { get; private set; } = null!;
    public ICommand AlwaysOnTopCommand { get; private set; } = null!;
    public ICommand ToggleSidePanelCommand { get; private set; } = null!;
    public ICommand ToggleShuffleCommand { get; private set; } = null!;
    public ICommand CycleRepeatCommand { get; private set; } = null!;
    public ICommand ToggleSubtitlesCommand { get; private set; } = null!;
    public ICommand SetAbLoopACommand { get; private set; } = null!;
    public ICommand SetAbLoopBCommand { get; private set; } = null!;
    public ICommand ClearAbLoopCommand { get; private set; } = null!;
    public ICommand ResetVideoCommand { get; private set; } = null!;
    public ICommand ResetAudioMixCommand { get; private set; } = null!;
    public ICommand ResetEqCommand { get; private set; } = null!;
    public ICommand SaveEqPresetCommand { get; private set; } = null!;
    public ICommand DeleteEqPresetCommand { get; private set; } = null!;
    public ICommand LoadSubtitleCommand { get; private set; } = null!;
    public ICommand RefreshSubtitlesCommand { get; private set; } = null!;
    public ICommand AddExternalSubtitleCommand { get; private set; } = null!;
    public ICommand ResumeHistoryCommand { get; private set; } = null!;
    public ICommand RemoveHistoryCommand { get; private set; } = null!;
    public ICommand ClearHistoryCommand { get; private set; } = null!;
    public ICommand OpenScreenshotCommand { get; private set; } = null!;
    public ICommand DeleteScreenshotCommand { get; private set; } = null!;
    public ICommand RefreshScreenshotsCommand { get; private set; } = null!;
    public ICommand OpenScreenshotsFolderCommand { get; private set; } = null!;
    public ICommand OpenLogsFolderCommand { get; private set; } = null!;
    public ICommand OpenAppDataFolderCommand { get; private set; } = null!;
    public ICommand OpenSettingsCommand { get; private set; } = null!;
    public ICommand ZoomInCommand { get; private set; } = null!;
    public ICommand ZoomOutCommand { get; private set; } = null!;
    public ICommand ZoomResetCommand { get; private set; } = null!;
    public ICommand ExitFullscreenCommand { get; private set; } = null!;

    private void InitializeCommands()
    {
        OpenFileCommand = new AsyncRelayCommand(OpenFileDialogAsync);
        AddFilesCommand = new AsyncRelayCommand(AddFilesDialogAsync);
        AddFolderCommand = new AsyncRelayCommand(AddFolderDialogAsync);
        OpenPlaylistCommand = new AsyncRelayCommand(OpenPlaylistDialogAsync);
        SavePlaylistCommand = new AsyncRelayCommand(SavePlaylistDialogAsync);
        SavePlaylistToLibraryCommand = new AsyncRelayCommand(SavePlaylistToLibraryAsync);
        RefreshPlaylistCommand = new AsyncRelayCommand(RefreshPlaylistAsync, () => _playlistSources.Count > 0);
        ClearPlaylistCommand = new AsyncRelayCommand(ClearPlaylistAsync);
        PlaySelectedCommand = new AsyncRelayCommand(p => PlayPlaylistItemAsync(p as PlaylistItem ?? SelectedPlaylistItem));
        RemovePlaylistItemCommand = new AsyncRelayCommand(p => RemovePlaylistItemAsync(p as PlaylistItem ?? SelectedPlaylistItem));
        MovePlaylistUpCommand = new RelayCommand(() => MovePlaylistItem(-1));
        MovePlaylistDownCommand = new RelayCommand(() => MovePlaylistItem(1));
        PlayPauseCommand = new AsyncRelayCommand(TogglePlayPauseAsync);
        StopCommand = new AsyncRelayCommand(StopAsync);
        NextCommand = new AsyncRelayCommand(NextAsync);
        PreviousCommand = new AsyncRelayCommand(PreviousAsync);
        SeekBackwardCommand = new AsyncRelayCommand(() => SeekRelativeAsync(-5));
        SeekForwardCommand = new AsyncRelayCommand(() => SeekRelativeAsync(5));
        SeekBackwardLongCommand = new AsyncRelayCommand(() => SeekRelativeAsync(-30));
        SeekForwardLongCommand = new AsyncRelayCommand(() => SeekRelativeAsync(30));
        VolumeUpCommand = new RelayCommand(VolumeUp);
        VolumeDownCommand = new RelayCommand(VolumeDown);
        ToggleMuteCommand = new RelayCommand(ToggleMute);
        SpeedUpCommand = new AsyncRelayCommand(() => SetSpeedAsync(NextSpeed(Speed)));
        SpeedDownCommand = new AsyncRelayCommand(() => SetSpeedAsync(PreviousSpeed(Speed)));
        SpeedResetCommand = new AsyncRelayCommand(() => SetSpeedAsync(1.0));
        FrameNextCommand = new AsyncRelayCommand(() => FrameStepAsync(forward: true));
        FrameBackCommand = new AsyncRelayCommand(() => FrameStepAsync(forward: false));
        TakeScreenshotCommand = new AsyncRelayCommand(TakeScreenshotAsync);
        FullscreenCommand = new RelayCommand(ToggleFullscreen);
        MiniPlayerCommand = new RelayCommand(ToggleMiniPlayer);
        AlwaysOnTopCommand = new RelayCommand(ToggleAlwaysOnTop);
        ToggleSidePanelCommand = new RelayCommand(ToggleSidePanel);
        ToggleShuffleCommand = new RelayCommand(() => IsShuffle = !IsShuffle);
        CycleRepeatCommand = new RelayCommand(CycleRepeatMode);
        ToggleSubtitlesCommand = new RelayCommand(ToggleSubtitles);
        SetAbLoopACommand = new AsyncRelayCommand(SetAbPointAAsync);
        SetAbLoopBCommand = new AsyncRelayCommand(SetAbPointBAsync);
        ClearAbLoopCommand = new AsyncRelayCommand(ClearAbLoopAsync, () => IsAbLoopActive);
        ResetVideoCommand = new RelayCommand(ResetVideoAdjustments);
        ResetAudioMixCommand = new AsyncRelayCommand(ResetAudioMixAsync);
        ResetEqCommand = new RelayCommand(ResetEq);
        SaveEqPresetCommand = new RelayCommand(SaveEqPreset);
        DeleteEqPresetCommand = new RelayCommand(DeleteEqPreset);
        LoadSubtitleCommand = new AsyncRelayCommand(LoadSubtitleDialogAsync);
        RefreshSubtitlesCommand = new AsyncRelayCommand(() => RefreshSubtitleOptionsAsync(keepSelection: true));
        AddExternalSubtitleCommand = new AsyncRelayCommand(p =>
            p is ExternalSubtitleCandidate candidate ? AddExternalSubtitleAsync(candidate) : Task.CompletedTask);
        ResumeHistoryCommand = new AsyncRelayCommand(p => ResumeHistoryAsync(p as HistoryEntry));
        RemoveHistoryCommand = new AsyncRelayCommand(p => RemoveHistoryAsync(p as HistoryEntry));
        ClearHistoryCommand = new AsyncRelayCommand(ClearHistoryAsync);
        OpenScreenshotCommand = new RelayCommand(p => OpenScreenshot(p as ScreenshotEntry));
        DeleteScreenshotCommand = new RelayCommand(p => DeleteScreenshot(p as ScreenshotEntry));
        RefreshScreenshotsCommand = new RelayCommand(RefreshScreenshots);
        OpenScreenshotsFolderCommand = new RelayCommand(OpenScreenshotsFolder);
        OpenLogsFolderCommand = new RelayCommand(OpenLogsFolder);
        OpenAppDataFolderCommand = new RelayCommand(OpenAppDataFolder);
        OpenSettingsCommand = new RelayCommand(RequestSettings);
        ZoomInCommand = new RelayCommand(() => ZoomBy(0.15));
        ZoomOutCommand = new RelayCommand(() => ZoomBy(-0.15));
        ZoomResetCommand = new RelayCommand(ResetZoom);
        ExitFullscreenCommand = new RelayCommand(ExitFullscreen);
        ReloadShortcuts();
    }

    private static readonly double[] SpeedSteps = [0.25, 0.5, 0.75, 1.0, 1.25, 1.5, 1.75, 2.0, 2.5, 3.0, 4.0];

    public IReadOnlyList<double> SpeedOptions { get; } = SpeedSteps;

    public double SpeedSelection
    {
        get => Speed;
        set
        {
            if (Math.Abs(value - Speed) < 0.001) return;
            Observe(SetSpeedAsync(value));
        }
    }

    /// <summary>Zamyka silnik i zapisuje stan przed wyjściem z aplikacji.</summary>
    public async Task ShutdownAsync()
    {
        if (_closing) return;
        _closing = true;
        _saveTimer.Stop();
        _statsTimer.Stop();
        _historyTimer.Stop();
        _eqTimer.Stop();
        _mixTimer.Stop();
        _videoTimer.Stop();
        _toastTimer.Stop();
        await SaveCurrentPositionAsync();
        SavePlaylistState();
        PersistActivePlaylistDocument();
        SaveState();
        await ShutdownTranscriptionAsync();
        await DisposeEngineAsync();
    }

    private static double NextSpeed(double current)
    {
        foreach (var step in SpeedSteps)
        {
            if (step > current + 0.001) return step;
        }

        return SpeedSteps[^1];
    }

    private static double PreviousSpeed(double current)
    {
        for (var i = SpeedSteps.Length - 1; i >= 0; i--)
        {
            if (SpeedSteps[i] < current - 0.001) return SpeedSteps[i];
        }

        return SpeedSteps[0];
    }

    private void ToggleSubtitles()
    {
        SubtitlesVisible = !SubtitlesVisible;
        ShowToast(SubtitlesVisible
            ? LocalizationService.Instance.T("Napisy włączone")
            : LocalizationService.Instance.T("Napisy wyłączone"));
    }

    private void ResetZoom()
    {
        _panX = 0;
        _panY = 0;
        _zoomLog2 = 0;
        OnPropertyChanged(nameof(PanX));
        OnPropertyChanged(nameof(PanY));
        OnPropertyChanged(nameof(ZoomLog2));
        OnPropertyChanged(nameof(ZoomText));
        QueueProperty(MpvProperties.VideoPanX, 0.0);
        QueueProperty(MpvProperties.VideoPanY, 0.0);
        QueueProperty(MpvProperties.VideoZoom, 0.0);
        Settings.VideoZoomLog2 = 0;
        ScheduleSave();
        ShowToast(LocalizationService.Instance.T("Zoom i przesunięcie zresetowane"));
    }

    private async Task LoadSubtitleDialogAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = LocalizationService.Instance.T("Wybierz plik napisów"),
            Filter = SupportedFormats.SubtitleFilter,
            Multiselect = false,
            InitialDirectory = _currentPath is not null
                ? Path.GetDirectoryName(_currentPath) ?? string.Empty
                : Settings.LastDirectory
        };

        if (dialog.ShowDialog() != true) return;
        await AddSubtitleFileAsync(dialog.FileName);
    }

    // ---------------- Wątek interfejsu ----------------

    private void Ui(Action action)
    {
        if (_dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            _dispatcher.BeginInvoke(action, DispatcherPriority.Normal);
        }
    }

    // ---------------- Skróty klawiszowe ----------------

    private void ReloadShortcuts()
    {
        _shortcuts.Clear();
        foreach (var (id, gesture) in Settings.Shortcuts)
        {
            if (ShortcutFormatter.TryParse(gesture, out var parsed) && parsed is { } value)
            {
                _shortcuts[id] = value;
            }
        }
    }

    /// <summary>
    /// Wykonuje akcję przypisaną do kombinacji klawiszy. Zwraca true, jeśli
    /// zdarzenie zostało obsłużone i nie powinno trafić dalej.
    /// </summary>
    public bool HandleKey(Key key, ModifierKeys modifiers)
    {
        if (key == Key.System) key = Key.System;
        if (key == Key.ImeProcessed) return false;

        if (key == Key.Escape && IsFullscreen)
        {
            ExitFullscreen();
            return true;
        }

        var normalized = modifiers & ShortcutGesture.ModifierMask;
        string? action = null;
        foreach (var (id, gesture) in _shortcuts)
        {
            if (gesture.Key == key && gesture.Modifiers == normalized)
            {
                action = id;
                break;
            }
        }

        if (action is null && key is >= Key.D0 and <= Key.D9 && normalized == ModifierKeys.None)
        {
            return false;
        }

        if (action is not null)
        {
            ExecuteShortcut(action);
            return true;
        }

        // Dodatkowe, zawsze dostępne skróty nawigacji, nawet jeśli użytkownik
        // usunął je z konfiguracji.
        if (normalized == ModifierKeys.None)
        {
            switch (key)
            {
                case Key.Escape when IsMiniPlayer:
                    ToggleMiniPlayer();
                    return true;
                case Key.F when IsFullscreen:
                    ToggleFullscreen();
                    return true;
            }
        }

        return false;
    }

    private void ExecuteShortcut(string id)
    {
        switch (id)
        {
            case ShortcutActions.OpenFile: Observe(OpenFileDialogAsync()); break;
            case ShortcutActions.PlayPause: Observe(TogglePlayPauseAsync()); break;
            case ShortcutActions.Stop: Observe(StopAsync()); break;
            case ShortcutActions.Next: Observe(NextAsync()); break;
            case ShortcutActions.Previous: Observe(PreviousAsync()); break;
            case ShortcutActions.SeekForward: Observe(SeekRelativeAsync(5)); break;
            case ShortcutActions.SeekBack: Observe(SeekRelativeAsync(-5)); break;
            case ShortcutActions.SeekForwardLong: Observe(SeekRelativeAsync(30)); break;
            case ShortcutActions.SeekBackLong: Observe(SeekRelativeAsync(-30)); break;
            case ShortcutActions.VolumeUp: VolumeUp(); ShowToast(LocalizationService.Instance.F("Głośność: {0}", VolumeText)); break;
            case ShortcutActions.VolumeDown: VolumeDown(); ShowToast(LocalizationService.Instance.F("Głośność: {0}", VolumeText)); break;
            case ShortcutActions.Mute: ToggleMute(); break;
            case ShortcutActions.Fullscreen: ToggleFullscreen(); break;
            case ShortcutActions.MiniPlayer: ToggleMiniPlayer(); break;
            case ShortcutActions.AlwaysOnTop: ToggleAlwaysOnTop(); break;
            case ShortcutActions.Screenshot: Observe(TakeScreenshotAsync()); break;
            case ShortcutActions.FrameNext: Observe(FrameStepAsync(true)); break;
            case ShortcutActions.FrameBack: Observe(FrameStepAsync(false)); break;
            case ShortcutActions.SpeedUp: Observe(SetSpeedAsync(NextSpeed(Speed))); break;
            case ShortcutActions.SpeedDown: Observe(SetSpeedAsync(PreviousSpeed(Speed))); break;
            case ShortcutActions.SpeedReset: Observe(SetSpeedAsync(1.0)); break;
            case ShortcutActions.ZoomIn: ZoomBy(0.15); break;
            case ShortcutActions.ZoomOut: ZoomBy(-0.15); break;
            case ShortcutActions.ZoomReset: ResetZoom(); break;
            case ShortcutActions.ToggleSidebar: ToggleSidePanel(); break;
            case ShortcutActions.ToggleSubtitles: ToggleSubtitles(); break;
            case ShortcutActions.AbLoopA: Observe(SetAbPointAAsync()); break;
            case ShortcutActions.AbLoopB: Observe(SetAbPointBAsync()); break;
            case ShortcutActions.AbLoopClear: Observe(ClearAbLoopAsync()); break;
            case ShortcutActions.OpenSettings: RequestSettings(); break;
        }
    }
}
