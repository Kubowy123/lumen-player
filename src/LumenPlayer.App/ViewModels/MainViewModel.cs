using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using LumenPlayer.App.Infrastructure;
using LumenPlayer.Core.Helpers;
using LumenPlayer.Core.Localization;
using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;
using LumenPlayer.Engine.Mpv;

namespace LumenPlayer.App.ViewModels;

public sealed class AspectRatioOption
{
    public AspectRatioOption(string name, string value)
    {
        Name = name;
        Value = value;
    }

    public string Name { get; }
    public string Value { get; }
    public string NameLocalized => LumenPlayer.Core.Localization.LocalizationService.Instance.T(Name);
    public override string ToString() => NameLocalized;
}

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly AppServices _services;
    private readonly IAppLogger _logger;
    private readonly Dispatcher _dispatcher;
    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private readonly Random _random = new();

    private readonly DispatcherTimer _eqTimer;
    private readonly DispatcherTimer _mixTimer;
    private readonly DispatcherTimer _videoTimer;
    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _toastTimer;
    private readonly DispatcherTimer _statsTimer;
    private readonly DispatcherTimer _historyTimer;
    private readonly Dictionary<string, object> _pendingProperties = new(StringComparer.Ordinal);
    private readonly PlaybackHistory _playbackHistory = new();
    private readonly ShuffleQueue _shuffleQueue;
    private bool _navigating;

    private MpvEngine? _engine;
    private IntPtr _videoHandle;
    private bool _initialized;
    private bool _closing;
    private bool _engineSoftwareFallback;
    private bool _recovering;
    private bool _changingFile;
    private bool _autoAdvanceSuppressed;
    private string? _currentPath;
    private string? _lastStoppedPath;
    private string? _autoSubtitlesPath;
    private int _currentIndex = -1;
    private bool _isSeeking;
    private double _position;
    private bool _suppressPositionUpdates;
    private double _dragStartPanX;
    private double _dragStartPanY;
    private DateTime _lastPositionUi = DateTime.MinValue;
    private DateTime _lastCpuSample = DateTime.MinValue;
    private TimeSpan _lastCpuTime;
    private bool _suppressSubtitleSelection;
    private bool _suppressAspect;
    private bool _suppressEqApply;
    private string _subtitleColor = "#FFFFFFFF";
    private string? _colorError;
    private string _subtitleOverlayText = string.Empty;
    private bool _showAbMarkers = true;
    private bool _highlightAbLoopRegion = true;

    private bool _hasMedia;
    private bool _hasVideo;
    private string _title = AppInfo.Name;
    private string _statusText = LocalizationService.Instance.T("Gotowy");
    private PlaybackStatus _status = PlaybackStatus.Empty;
    private bool _isPlaying;
    private bool _isBuffering;
    private bool _isBusy;
    private string _busyText = LocalizationService.Instance.T("Otwieranie…");
    private double _duration;
    private double _volume = 100;
    private bool _muted;
    private double _speed = 1.0;
    private MediaInfo? _mediaInfo;
    private string _engineStatusKey = "Silnik mpv: uruchamianie…";
    private string _engineStatusText = LocalizationService.Instance.T("Silnik mpv: uruchamianie…");
    private string _cpuText = "CPU —";
    private string _memoryText = "RAM —";
    private string _videoInfoText = "—";
    private bool _isSidePanelOpen = true;
    private int _selectedPanelIndex;
    private bool _isFullscreen;
    private bool _isMiniPlayer;
    private bool _alwaysOnTop;
    private string _toastMessage = string.Empty;
    private bool _isToastVisible;

    private double _brightness;
    private double _contrast;
    private double _saturation;
    private double _gamma;
    private double _sharpen;
    private double _zoomLog2;
    private double _panX;
    private double _panY;
    private bool _deinterlace;
    private AspectRatioOption? _selectedAspectRatio;
    private double? _abStart;
    private double? _abEnd;
    private bool _subtitlesVisible = true;
    private double _subtitleFontSize = 55;
    private double _subtitlePosition = 95;
    private double _subtitleDelaySeconds;
    private double _audioDelaySeconds;
    private bool _eqEnabled;
    private double _eqPreamp;
    private EqPreset? _selectedEqPreset;
    private SubtitleOptionViewModel? _selectedSubtitleOption;
    private PlaylistItem? _selectedPlaylistItem;
    private bool _isShuffle;
    private RepeatMode _repeatMode;
    private bool _isHistoryEmpty = true;
    private bool _isScreenshotsEmpty = true;
    private string? _playlistFilter;
    private string? _activePlaylistPath;
    private string _activePlaylistName = "Playlista";
    private readonly List<string> _playlistSources = [];
    private string? _lastPlayedPath;
    private PlaylistLibraryEntry? _selectedLibraryPlaylist;
    private bool _suppressLibrarySelection;

    public MainViewModel(AppServices services, IEnumerable<string>? startupFiles = null)
    {
        _services = services;
        _logger = services.Logger;
        _dispatcher = Dispatcher.CurrentDispatcher;
        _shuffleQueue = new ShuffleQueue(_random);
        StartupFiles = (startupFiles ?? []).Where(path => File.Exists(path) || Directory.Exists(path)).ToList();
        var settings = services.Settings;

        _volume = Math.Clamp(settings.Volume, 0, 130);
        _muted = settings.Muted;
        _speed = Math.Clamp(settings.Speed, 0.25, 4);
        _isSidePanelOpen = settings.ShowSidePanel;
        _selectedPanelIndex = (int)settings.SelectedPanel;
        _alwaysOnTop = settings.AlwaysOnTop;
        _brightness = settings.VideoBrightness;
        _contrast = settings.VideoContrast;
        _saturation = settings.VideoSaturation;
        _gamma = settings.VideoGamma;
        _sharpen = settings.VideoSharpen;
        _zoomLog2 = settings.VideoZoomLog2;
        _deinterlace = settings.Deinterlace;
        _subtitleFontSize = settings.SubtitleFontSize;
        _subtitlePosition = settings.SubtitlePosition;
        _subtitleDelaySeconds = settings.SubtitleDelayMs / 1000.0;
        _audioDelaySeconds = settings.AudioDelaySeconds;
        _subtitlesVisible = settings.SubtitlesVisible;
        _subtitleColor = NormalizeColor(settings.SubtitleColor) ?? "#FFFFFFFF";
        _eqEnabled = settings.EqEnabled;
        _eqPreamp = settings.EqPreampDb;
        _isShuffle = settings.Shuffle;
        _repeatMode = settings.RepeatMode;
        _showAbMarkers = settings.ShowAbMarkers;
        _highlightAbLoopRegion = settings.HighlightAbLoopRegion;

        _eqTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
        _eqTimer.Tick += OnEqTimerTick;
        _mixTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _mixTimer.Tick += OnMixTimerTick;
        _videoTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _videoTimer.Tick += OnVideoTimerTick;
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SaveState();
        };
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2800) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            IsToastVisible = false;
        };
        _statsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _statsTimer.Tick += (_, _) => UpdatePerformanceStats();
        _historyTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _historyTimer.Tick += (_, _) => SaveCurrentPosition();

        AspectRatios =
        [
            new AspectRatioOption("Automatyczny", "no"),
            new AspectRatioOption("16:9", "16:9"),
            new AspectRatioOption("4:3", "4:3"),
            new AspectRatioOption("21:9", "21:9"),
            new AspectRatioOption("2.39:1", "2.39:1"),
            new AspectRatioOption("1:1", "1:1"),
            new AspectRatioOption("9:16 (pionowo)", "9:16")
        ];
        _selectedAspectRatio = AspectRatios.FirstOrDefault(o =>
            string.Equals(o.Value, settings.VideoAspectRatio, StringComparison.OrdinalIgnoreCase)) ?? AspectRatios[0];

        CreateEqBands(settings);
        RefreshEqPresets(settings.EqPresetName);
        LoadPlaylistFromDisk();
        RefreshPlaylistLibrary();
        InitializePlaybackModeState();
        InitializeCommands();
        InitializeTranscription();
        InitializePreTranscription();
    }

    public IReadOnlyList<string> StartupFiles { get; }
    public AppSettings Settings => _services.Settings;
    public AppPaths Paths => _services.Paths;
    public IAppLogger Logger => _logger;

    /// <summary>Wersja aplikacji pokazywana na pasku stanu.</summary>
    public string AppVersionText => $"{AppInfo.Name} {AppInfo.VersionDisplay}";

    /// <summary>Skrót aktualnie wybranego języka widoczny na przycisku w pasku tytułu.</summary>
    public string LanguageBadge => LocalizationService.Instance.SelectedLanguage switch
    {
        AppLanguage.Polish => "PL",
        AppLanguage.English => "EN",
        _ => "AUTO"
    };

    /// <summary>Pełna nazwa wybranego języka w podpowiedzi przycisku.</summary>
    public string LanguageToolTip
    {
        get
        {
            var localization = LocalizationService.Instance;
            var name = localization.SelectedLanguage switch
            {
                AppLanguage.Polish => localization.T("Polski"),
                AppLanguage.English => "English",
                _ => localization.T("Systemowy (eksperymentalny)")
            };

            return localization.T("Język interfejsu") + ": " + name;
        }
    }

    public event EventHandler<bool>? FullscreenChanged;
    public event EventHandler<bool>? MiniPlayerChanged;
    public event EventHandler? SettingsRequested;

    public ObservableCollection<PlaylistItem> Playlist { get; } = [];
    public ObservableCollection<PlaylistLibraryEntry> LibraryPlaylists { get; } = [];
    public ObservableCollection<AudioTrackViewModel> AudioTracks { get; } = [];
    public ObservableCollection<EqBandViewModel> EqBands { get; } = [];
    public ObservableCollection<EqPreset> EqPresets { get; } = [];
    public ObservableCollection<SubtitleOptionViewModel> SubtitleOptions { get; } = [];
    public ObservableCollection<ExternalSubtitleCandidate> ExternalSubtitleCandidates { get; } = [];
    public ObservableCollection<HistoryEntry> HistoryItems { get; } = [];
    public ObservableCollection<ScreenshotEntry> Screenshots { get; } = [];
    public ObservableCollection<KeyValuePair<string, string>> MetadataItems { get; } = [];
    public IReadOnlyList<AspectRatioOption> AspectRatios { get; }

    public static IReadOnlyList<string> SubtitleColors { get; } =
        ["#FFFFFFFF", "#FFFFEB3B", "#FF80DEEA", "#FFA5D6A7", "#FFFFCC80", "#FFF48FB1", "#FFFF8A80"];

    // ---------------- Odtwarzanie ----------------

    public bool HasMedia
    {
        get => _hasMedia;
        private set
        {
            if (SetProperty(ref _hasMedia, value))
            {
                RaiseMediaState();
            }
        }
    }

    public bool HasVideo
    {
        get => _hasVideo;
        private set
        {
            if (SetProperty(ref _hasVideo, value))
            {
                RaiseMediaState();
            }
        }
    }

    public bool IsVideoSurfaceVisible => _hasMedia && _hasVideo;
    public bool ShowWelcome => !_hasMedia;
    public bool ShowAudioPlaceholder => _hasMedia && !_hasVideo;

    private void RaiseMediaState()
    {
        OnPropertyChanged(nameof(IsVideoSurfaceVisible));
        OnPropertyChanged(nameof(ShowWelcome));
        OnPropertyChanged(nameof(ShowAudioPlaceholder));
        OnPropertyChanged(nameof(ShowSubtitleOverlay));
        OnPropertyChanged(nameof(WindowTitle));
    }

    public string Title
    {
        get => _title;
        private set
        {
            if (SetProperty(ref _title, value))
            {
                OnPropertyChanged(nameof(WindowTitle));
            }
        }
    }

    public string WindowTitle => HasMedia ? $"{Title} — {AppInfo.Name}" : AppInfo.Name;

    public PlaybackStatus Status => _status;

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public bool IsPlaying
    {
        get => _isPlaying;
        private set
        {
            if (SetProperty(ref _isPlaying, value))
            {
                OnPropertyChanged(nameof(PlayPauseGlyph));
                OnPropertyChanged(nameof(PlayPauseTooltip));
            }
        }
    }

    public bool IsPaused => _status == PlaybackStatus.Paused;
    public bool IsEmpty => _status == PlaybackStatus.Empty;
    public bool IsBuffering
    {
        get => _isBuffering;
        private set => SetProperty(ref _isBuffering, value);
    }

    public string PlayPauseGlyph => IsPlaying ? "\uE769" : "\uE768";
    public string PlayPauseTooltip => IsPlaying
        ? LocalizationService.Instance.T("Pauza (Spacja)")
        : LocalizationService.Instance.T("Odtwórz (Spacja)");

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    public string BusyText
    {
        get => _busyText;
        private set => SetProperty(ref _busyText, value);
    }

    public double Position
    {
        get => _position;
        set
        {
            var clamped = Math.Clamp(value, 0, Math.Max(0.01, _duration));
            if (SetProperty(ref _position, clamped))
            {
                OnPropertyChanged(nameof(PositionText));
            }
        }
    }

    public double Duration
    {
        get => _duration;
        private set
        {
            var clamped = Math.Max(0, value);
            if (SetProperty(ref _duration, clamped))
            {
                OnPropertyChanged(nameof(DurationText));
            }
        }
    }

    public string PositionText => TimeFormatter.FormatDuration(Position);
    public string DurationText => TimeFormatter.FormatDuration(Duration);

    public double Volume
    {
        get => _volume;
        set
        {
            var clamped = Math.Clamp(Math.Round(value), 0, 130);
            if (SetProperty(ref _volume, clamped))
            {
                OnPropertyChanged(nameof(VolumeText));
                OnPropertyChanged(nameof(VolumeGlyph));
                if (_engine is { IsRunning: true })
                {
                    if (HasMedia &&
                        Math.Abs(
                            MpvAudioGraphBuilder.GetLimiterCeiling(clamped) -
                            MpvAudioGraphBuilder.GetLimiterCeiling(_lastAudioGraphVolume)) > 0.002)
                    {
                        // Sufit limitatora zależy od końcowego wzmocnienia mpv (>100%).
                        // Najpierw przebudowujemy graf z nowym sufitem, a dopiero potem
                        // zmieniamy głośność mpv (robi to ApplyAudioGraphAsync), żeby
                        // przez chwilę nie grał stary, zbyt wysoki sufit.
                        ScheduleEqApply();
                    }
                    else
                    {
                        Observe(_engine.SetVolumeAsync(clamped));
                    }
                }

                _services.Settings.Volume = clamped;
                ScheduleSave();
            }
        }
    }

    public string VolumeText => $"{(int)Math.Round(Volume)}%";
    public string VolumeGlyph => _muted || Volume <= 0 ? "\uE74F" : Volume < 45 ? "\uE993" : "\uE767";

    public bool Muted
    {
        get => _muted;
        private set
        {
            if (SetProperty(ref _muted, value))
            {
                OnPropertyChanged(nameof(VolumeGlyph));
                OnPropertyChanged(nameof(MuteGlyph));
                _services.Settings.Muted = value;
                if (_engine is { IsRunning: true })
                {
                    Observe(_engine.SetMuteAsync(value));
                }

                ScheduleSave();
            }
        }
    }

    public string MuteGlyph => Muted ? "\uE74F" : "\uE767";

    public double Speed
    {
        get => _speed;
        private set
        {
            if (SetProperty(ref _speed, value))
            {
                OnPropertyChanged(nameof(SpeedText));
                OnPropertyChanged(nameof(SpeedSelection));
                _services.Settings.Speed = value;
                if (_engine is { IsRunning: true })
                {
                    Observe(_engine.SetSpeedAsync(value));
                }

                ScheduleSave();
            }
        }
    }

    public string SpeedText => TimeFormatter.FormatSpeed(Speed);

    public MediaInfo? MediaInfo
    {
        get => _mediaInfo;
        private set
        {
            if (SetProperty(ref _mediaInfo, value))
            {
                OnPropertyChanged(nameof(HasMediaInfo));
                OnPropertyChanged(nameof(AudioOnlyTitle));
                OnPropertyChanged(nameof(AudioOnlySubtitle));
                OnPropertyChanged(nameof(VideoInfoText));
            }
        }
    }

    public bool HasMediaInfo => MediaInfo is not null;
    public string AudioOnlyTitle => MediaInfo?.Title ?? Title;
    public string AudioOnlySubtitle => MediaInfo is null
        ? LocalizationService.Instance.T("Plik audio")
        : $"{MediaInfo.AudioCodecDisplay} · {MediaInfo.DurationDisplay}" +
          (MediaInfo.AudioBitrate is > 0 ? $" · {MediaInfo.AudioBitrateDisplay}" : string.Empty);

    public string EngineStatusText
    {
        get => _engineStatusText;
        private set => SetProperty(ref _engineStatusText, value);
    }

    private void SetEngineStatus(string polishKey)
    {
        _engineStatusKey = polishKey;
        EngineStatusText = LocalizationService.Instance.T(polishKey);
    }

    public string CpuText
    {
        get => _cpuText;
        private set => SetProperty(ref _cpuText, value);
    }

    public string MemoryText
    {
        get => _memoryText;
        private set => SetProperty(ref _memoryText, value);
    }

    public string VideoInfoText
    {
        get => _videoInfoText;
        private set => SetProperty(ref _videoInfoText, value);
    }

    // ---------------- Interfejs ----------------

    public bool IsSidePanelOpen
    {
        get => _isSidePanelOpen;
        private set
        {
            if (SetProperty(ref _isSidePanelOpen, value))
            {
                _services.Settings.ShowSidePanel = value;
                ScheduleSave();
            }
        }
    }

    public int SelectedPanelIndex
    {
        get => _selectedPanelIndex;
        set
        {
            var clamped = Math.Clamp(value, 0, 6);
            if (SetProperty(ref _selectedPanelIndex, clamped))
            {
                _services.Settings.SelectedPanel = (SidePanelKind)clamped;
                ScheduleSave();
            }
        }
    }

    public bool IsFullscreen
    {
        get => _isFullscreen;
        private set
        {
            if (SetProperty(ref _isFullscreen, value))
            {
                FullscreenChanged?.Invoke(this, value);
            }
        }
    }

    public bool IsMiniPlayer
    {
        get => _isMiniPlayer;
        private set
        {
            if (SetProperty(ref _isMiniPlayer, value))
            {
                _services.Settings.MiniPlayer = value;
                MiniPlayerChanged?.Invoke(this, value);
            }
        }
    }

    public bool AlwaysOnTop
    {
        get => _alwaysOnTop;
        set
        {
            if (SetProperty(ref _alwaysOnTop, value))
            {
                _services.Settings.AlwaysOnTop = value;
                ScheduleSave();
                ShowToast(value
                    ? LocalizationService.Instance.T("Okno zawsze na wierzchu")
                    : LocalizationService.Instance.T("Wyłączono zawsze na wierzchu"), osd: false);
            }
        }
    }

    public string ToastMessage
    {
        get => _toastMessage;
        private set => SetProperty(ref _toastMessage, value);
    }

    public bool IsToastVisible
    {
        get => _isToastVisible;
        private set => SetProperty(ref _isToastVisible, value);
    }

    // ---------------- Obraz ----------------

    public double Brightness
    {
        get => _brightness;
        set
        {
            if (SetProperty(ref _brightness, Math.Clamp(Math.Round(value), -100, 100)))
            {
                QueueProperty(MpvProperties.Brightness, _brightness);
                _services.Settings.VideoBrightness = _brightness;
                ScheduleSave();
            }
        }
    }

    public double Contrast
    {
        get => _contrast;
        set
        {
            if (SetProperty(ref _contrast, Math.Clamp(Math.Round(value), -100, 100)))
            {
                QueueProperty(MpvProperties.Contrast, _contrast);
                _services.Settings.VideoContrast = _contrast;
                ScheduleSave();
            }
        }
    }

    public double Saturation
    {
        get => _saturation;
        set
        {
            if (SetProperty(ref _saturation, Math.Clamp(Math.Round(value), -100, 100)))
            {
                QueueProperty(MpvProperties.Saturation, _saturation);
                _services.Settings.VideoSaturation = _saturation;
                ScheduleSave();
            }
        }
    }

    public double Gamma
    {
        get => _gamma;
        set
        {
            if (SetProperty(ref _gamma, Math.Clamp(Math.Round(value), -100, 100)))
            {
                QueueProperty(MpvProperties.Gamma, _gamma);
                _services.Settings.VideoGamma = _gamma;
                ScheduleSave();
            }
        }
    }

    public double Sharpen
    {
        get => _sharpen;
        set
        {
            if (SetProperty(ref _sharpen, Math.Clamp(Math.Round(value, 2), -1, 1)))
            {
                QueueProperty(MpvProperties.Sharpness, _sharpen);
                _services.Settings.VideoSharpen = _sharpen;
                ScheduleSave();
            }
        }
    }

    public double ZoomLog2
    {
        get => _zoomLog2;
        set
        {
            var clamped = Math.Clamp(Math.Round(value, 3), -3, 3);
            if (SetProperty(ref _zoomLog2, clamped))
            {
                OnPropertyChanged(nameof(ZoomText));
                QueueProperty(MpvProperties.VideoZoom, clamped);
                _services.Settings.VideoZoomLog2 = clamped;
                ScheduleSave();
            }
        }
    }

    public string ZoomText => $"{Math.Pow(2, ZoomLog2) * 100:0}%";

    public double PanX
    {
        get => _panX;
        set
        {
            var clamped = Math.Clamp(Math.Round(value, 4), -3, 3);
            if (SetProperty(ref _panX, clamped))
            {
                QueueProperty(MpvProperties.VideoPanX, clamped);
            }
        }
    }

    public double PanY
    {
        get => _panY;
        set
        {
            var clamped = Math.Clamp(Math.Round(value, 4), -3, 3);
            if (SetProperty(ref _panY, clamped))
            {
                QueueProperty(MpvProperties.VideoPanY, clamped);
            }
        }
    }

    public AspectRatioOption? SelectedAspectRatio
    {
        get => _selectedAspectRatio;
        set
        {
            if (SetProperty(ref _selectedAspectRatio, value) && value is not null && !_suppressAspect)
            {
                if (_engine is { IsRunning: true })
                {
                    Observe(_engine.SetPropertyAsync(MpvProperties.VideoAspectOverride, value.Value));
                }

                _services.Settings.VideoAspectRatio = value.Value;
                ScheduleSave();
            }
        }
    }

    public bool Deinterlace
    {
        get => _deinterlace;
        set
        {
            if (SetProperty(ref _deinterlace, value))
            {
                QueueProperty(MpvProperties.Deinterlace, value ? "yes" : "no");
                _services.Settings.Deinterlace = value;
                ScheduleSave();
            }
        }
    }

    // ---------------- A-B, opóźnienia ----------------

    public double? AbLoopStart => _abStart;
    public double? AbLoopEnd => _abEnd;
    public bool IsAbLoopActive => _abStart is not null || _abEnd is not null;

    public string AbLoopText
    {
        get
        {
            if (_abStart is null && _abEnd is null) return LocalizationService.Instance.T("A-B: wyłączona");
            var a = _abStart is null ? "—" : TimeFormatter.FormatDuration(_abStart.Value);
            var b = _abEnd is null ? "—" : TimeFormatter.FormatDuration(_abEnd.Value);
            return LocalizationService.Instance.F("A-B: {0} — {1}", a, b);
        }
    }

    public bool ShowAbMarkers
    {
        get => _showAbMarkers;
        private set => SetProperty(ref _showAbMarkers, value);
    }

    public bool HighlightAbLoopRegion
    {
        get => _highlightAbLoopRegion;
        private set => SetProperty(ref _highlightAbLoopRegion, value);
    }

    /// <summary>Bieżąca linia napisów odczytana z mpv — używana nad okładką pliku audio.</summary>
    public string SubtitleOverlayText
    {
        get => _subtitleOverlayText;
        private set
        {
            if (SetProperty(ref _subtitleOverlayText, value))
            {
                OnPropertyChanged(nameof(ShowSubtitleOverlay));
            }
        }
    }

    public bool ShowSubtitleOverlay =>
        _hasMedia && !_hasVideo && _subtitlesVisible && !string.IsNullOrWhiteSpace(_subtitleOverlayText);

    public double AudioDelaySeconds
    {
        get => _audioDelaySeconds;
        set
        {
            var clamped = Math.Clamp(Math.Round(value, 3), -10, 10);
            if (SetProperty(ref _audioDelaySeconds, clamped))
            {
                OnPropertyChanged(nameof(AudioDelayText));
                if (_engine is { IsRunning: true })
                {
                    Observe(_engine.SetAudioDelayAsync(clamped));
                }

                _services.Settings.AudioDelaySeconds = clamped;
                ScheduleSave();
            }
        }
    }

    public string AudioDelayText => $"{AudioDelaySeconds * 1000:+0;-0;0} ms";

    // ---------------- Napisy ----------------

    public bool SubtitlesVisible
    {
        get => _subtitlesVisible;
        set
        {
            if (SetProperty(ref _subtitlesVisible, value))
            {
                if (_engine is { IsRunning: true })
                {
                    Observe(_engine.SetSubtitleVisibilityAsync(value));
                }

                OnPropertyChanged(nameof(ShowSubtitleOverlay));
                _services.Settings.SubtitlesVisible = value;
                ScheduleSave();
            }
        }
    }

    public double SubtitleFontSize
    {
        get => _subtitleFontSize;
        set
        {
            var clamped = Math.Clamp(Math.Round(value), 8, 160);
            if (SetProperty(ref _subtitleFontSize, clamped))
            {
                OnPropertyChanged(nameof(SubtitleFontSizeText));
                if (_engine is { IsRunning: true })
                {
                    Observe(_engine.SetSubtitleFontSizeAsync(clamped));
                }

                _services.Settings.SubtitleFontSize = clamped;
                ScheduleSave();
            }
        }
    }

    public string SubtitleFontSizeText => $"{SubtitleFontSize:0}";

    public double SubtitlePosition
    {
        get => _subtitlePosition;
        set
        {
            var clamped = Math.Clamp(Math.Round(value), 0, 100);
            if (SetProperty(ref _subtitlePosition, clamped))
            {
                OnPropertyChanged(nameof(SubtitlePositionText));
                if (_engine is { IsRunning: true })
                {
                    Observe(_engine.SetSubtitlePositionAsync(clamped));
                }

                _services.Settings.SubtitlePosition = clamped;
                ScheduleSave();
            }
        }
    }

    public string SubtitlePositionText => $"{SubtitlePosition:0}";

    public double SubtitleDelaySeconds
    {
        get => _subtitleDelaySeconds;
        set
        {
            var clamped = Math.Clamp(Math.Round(value, 3), -30, 30);
            if (SetProperty(ref _subtitleDelaySeconds, clamped))
            {
                OnPropertyChanged(nameof(SubtitleDelayText));
                if (_engine is { IsRunning: true })
                {
                    Observe(_engine.SetSubtitleDelayAsync(clamped));
                }

                _services.Settings.SubtitleDelayMs = (int)Math.Round(clamped * 1000);
                ScheduleSave();
            }
        }
    }

    public string SubtitleDelayText => $"{SubtitleDelaySeconds * 1000:+0;-0;0} ms";

    public string SubtitleColor
    {
        get => _subtitleColor;
        set
        {
            var normalized = NormalizeColor(value);
            if (normalized is null)
            {
                ColorError = LocalizationService.Instance.T("Kolor musi mieć format #AARRGGBB lub #RRGGBB.");
                OnPropertyChanged();
                return;
            }

            ColorError = null;
            if (SetProperty(ref _subtitleColor, normalized))
            {
                if (_engine is { IsRunning: true })
                {
                    Observe(_engine.SetSubtitleColorAsync(normalized));
                }

                _services.Settings.SubtitleColor = normalized;
                ScheduleSave();
            }
        }
    }

    public string? ColorError
    {
        get => _colorError;
        private set => SetProperty(ref _colorError, value);
    }

    public SubtitleOptionViewModel? SelectedSubtitleOption
    {
        get => _selectedSubtitleOption;
        set
        {
            if (SetProperty(ref _selectedSubtitleOption, value) && !_suppressSubtitleSelection && value is not null)
            {
                Observe(ApplySubtitleOptionAsync(value));
            }
        }
    }

    // ---------------- Equalizer ----------------

    public bool EqEnabled
    {
        get => _eqEnabled;
        set
        {
            if (SetProperty(ref _eqEnabled, value))
            {
                _services.Settings.EqEnabled = value;
                OnPropertyChanged(nameof(EqStatusText));
                ScheduleEqApply();
            }
        }
    }

    public double EqPreamp
    {
        get => _eqPreamp;
        set
        {
            var clamped = Math.Clamp(Math.Round(value, 1), -12, 12);
            if (SetProperty(ref _eqPreamp, clamped))
            {
                OnPropertyChanged(nameof(EqPreampText));
                _services.Settings.EqPreampDb = clamped;
                ScheduleEqApply();
            }
        }
    }

    public string EqPreampText => $"{EqPreamp:+0.0;-0.0;0.0} dB";

    public string EqStatusText
    {
        get
        {
            if (!EqEnabled) return LocalizationService.Instance.T("EQ wyłączony");
            var active = EqBands.Count(b => Math.Abs(b.Gain) > 0.05);
            return active == 0
                ? LocalizationService.Instance.T("EQ aktywny · pasma płaskie")
                : LocalizationService.Instance.F(active == 1 ? "EQ aktywny · {0} pasmo" : "EQ aktywny · {0} pasma", active);
        }
    }

    public EqPreset? SelectedEqPreset
    {
        get => _selectedEqPreset;
        set
        {
            if (SetProperty(ref _selectedEqPreset, value) && value is not null)
            {
                ApplyEqPreset(value);
            }
        }
    }

    // ---------------- Playlista ----------------

    public PlaylistLibraryEntry? SelectedLibraryPlaylist
    {
        get => _selectedLibraryPlaylist;
        set
        {
            if (!SetProperty(ref _selectedLibraryPlaylist, value) || _suppressLibrarySelection)
            {
                return;
            }

            if (value is not null)
            {
                Observe(OpenLibraryPlaylistAsync(value));
            }
        }
    }

    public string ActivePlaylistName => _activePlaylistName;

    public bool HasLibraryPlaylists => LibraryPlaylists.Count > 0;

    public bool HasPlaylistSources => _playlistSources.Count > 0;

    public PlaylistItem? SelectedPlaylistItem
    {
        get => _selectedPlaylistItem;
        set => SetProperty(ref _selectedPlaylistItem, value);
    }

    public string? PlaylistFilter
    {
        get => _playlistFilter;
        set
        {
            if (SetProperty(ref _playlistFilter, value))
            {
                OnPropertyChanged(nameof(FilteredPlaylist));
                OnPropertyChanged(nameof(PlaylistCountText));
            }
        }
    }

    public IEnumerable<PlaylistItem> FilteredPlaylist
    {
        get
        {
            if (string.IsNullOrWhiteSpace(PlaylistFilter))
            {
                return Playlist;
            }

            var query = PlaylistFilter.Trim();
            return Playlist.Where(item =>
                item.DisplayTitle.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.FileName.Contains(query, StringComparison.OrdinalIgnoreCase));
        }
    }

    public string PlaylistCountText => string.IsNullOrWhiteSpace(PlaylistFilter)
        ? LocalizationService.Instance.F(Playlist.Count == 1 ? "{0} pozycja" : "{0} pozycji", Playlist.Count)
        : LocalizationService.Instance.F("{0} z {1}", FilteredPlaylist.Count(), Playlist.Count);

    public bool HasPlaylist => Playlist.Count > 0;

    public bool IsShuffle
    {
        get => _isShuffle;
        set
        {
            if (!SetProperty(ref _isShuffle, value)) return;
            _services.Settings.Shuffle = value;
            OnPropertyChanged(nameof(PlaybackModeText));
            if (value)
            {
                ResetShuffleState();
            }
            else
            {
                _shuffleQueue.Clear();
                _playbackHistory.Reset(EffectiveCurrentItem?.Path);
            }

            ScheduleSave();
            ShowToast(value
                ? LocalizationService.Instance.T("Odtwarzanie losowe: włączone")
                : LocalizationService.Instance.T("Odtwarzanie losowe: wyłączone"), osd: false);
        }
    }

    public RepeatMode RepeatMode
    {
        get => _repeatMode;
        private set
        {
            if (!SetProperty(ref _repeatMode, value)) return;
            OnPropertyChanged(nameof(RepeatModeGlyph));
            OnPropertyChanged(nameof(RepeatModeTooltip));
            OnPropertyChanged(nameof(IsRepeatActive));
            OnPropertyChanged(nameof(IsRepeatAll));
            OnPropertyChanged(nameof(IsRepeatOne));
            OnPropertyChanged(nameof(PlaybackModeText));
            _services.Settings.RepeatMode = value;
            Observe(ApplyLoopModeAsync());
            ScheduleSave();
        }
    }

    public string RepeatModeGlyph => RepeatMode switch
    {
        RepeatMode.One => "\uE8ED",
        RepeatMode.All => "\uE8EE",
        _ => "\uE8EE"
    };

    public string RepeatModeTooltip => RepeatMode switch
    {
        RepeatMode.One => LocalizationService.Instance.T("Powtarzanie: jeden materiał (kliknij, aby zmienić)"),
        RepeatMode.All => LocalizationService.Instance.T("Powtarzanie: cała playlista (kliknij, aby zmienić)"),
        _ => LocalizationService.Instance.T("Powtarzanie: wyłączone (kliknij, aby włączyć)")
    };

    public bool IsRepeatActive => RepeatMode != RepeatMode.None;
    public bool IsRepeatAll => RepeatMode == RepeatMode.All;
    public bool IsRepeatOne => RepeatMode == RepeatMode.One;

    /// <summary>Zwięzły opis aktywnych trybów playlisty (np. w podpowiedzi).</summary>
    public string PlaybackModeText
    {
        get
        {
            var modes = new List<string>();
            if (IsShuffle) modes.Add(LocalizationService.Instance.T("losowo"));
            modes.Add(RepeatMode switch
            {
                RepeatMode.All => LocalizationService.Instance.T("powtarzanie playlisty"),
                RepeatMode.One => LocalizationService.Instance.T("powtarzanie materiału"),
                _ => LocalizationService.Instance.T("bez powtarzania")
            });
            return string.Join(" · ", modes);
        }
    }

    public bool IsHistoryEmpty
    {
        get => _isHistoryEmpty;
        private set => SetProperty(ref _isHistoryEmpty, value);
    }

    public bool IsScreenshotsEmpty
    {
        get => _isScreenshotsEmpty;
        private set => SetProperty(ref _isScreenshotsEmpty, value);
    }

    /// <summary>Liczba zrzutów ekranu z poprawną formą językową.</summary>
    public string ScreenshotsCountText => Screenshots.Count == 1
        ? LocalizationService.Instance.T("1 plik")
        : LocalizationService.Instance.F("{0} plików", Screenshots.Count);

    // ---------------- Pomocnicze ----------------

    private void Observe(Task task)
    {
        _ = ObserveCoreAsync(task);
    }

    private async Task ObserveCoreAsync(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Operacja mpv nie powiodła się: {ex.Message}");
        }
    }

    private void ScheduleSave()
    {
        if (_closing) return;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void ShowToast(string message, bool osd = true)
    {
        ToastMessage = message;
        IsToastVisible = true;
        _toastTimer.Stop();
        _toastTimer.Start();
        if (osd && _engine is { IsRunning: true })
        {
            Observe(_engine.ShowTextAsync(message, 1400));
        }
    }

    /// <summary>Odświeża teksty zależne od języka po jego zmianie w trakcie działania.</summary>
    public void RefreshLocalization()
    {
        OnAllPropertiesChanged();
        RefreshStatusText();
        EngineStatusText = LocalizationService.Instance.T(_engineStatusKey);
        _ = RefreshAudioTracksAsync();
        _ = RefreshSubtitleOptionsAsync(keepSelection: true);
    }

    private void RefreshStatusText()
    {
        var known = new HashSet<string>(StringComparer.Ordinal)
        {
            "Otwieranie…", "Odtwarzanie", "Pauza", "Zatrzymano", "Buforowanie…",
            "Zakończono odtwarzanie", "Błąd", "Gotowy"
        };
        if (!known.Contains(_statusText))
        {
            return;
        }

        StatusText = _status switch
        {
            PlaybackStatus.Opening => LocalizationService.Instance.T("Otwieranie…"),
            PlaybackStatus.Playing => LocalizationService.Instance.T("Odtwarzanie"),
            PlaybackStatus.Paused => LocalizationService.Instance.T("Pauza"),
            PlaybackStatus.Stopped => LocalizationService.Instance.T("Zatrzymano"),
            PlaybackStatus.Buffering => LocalizationService.Instance.T("Buforowanie…"),
            PlaybackStatus.Ended => LocalizationService.Instance.T("Zakończono odtwarzanie"),
            PlaybackStatus.Error => LocalizationService.Instance.T("Błąd"),
            _ => LocalizationService.Instance.T("Gotowy")
        };
    }

    private void SetStatus(PlaybackStatus status, string? text = null, bool? playing = null)
    {
        if (SetProperty(ref _status, status, nameof(Status)))
        {
            OnPropertyChanged(nameof(IsPaused));
            OnPropertyChanged(nameof(IsEmpty));
        }

        IsPlaying = playing ?? status == PlaybackStatus.Playing;
        StatusText = text ?? status switch
        {
            PlaybackStatus.Opening => LocalizationService.Instance.T("Otwieranie…"),
            PlaybackStatus.Playing => LocalizationService.Instance.T("Odtwarzanie"),
            PlaybackStatus.Paused => LocalizationService.Instance.T("Pauza"),
            PlaybackStatus.Stopped => LocalizationService.Instance.T("Zatrzymano"),
            PlaybackStatus.Buffering => LocalizationService.Instance.T("Buforowanie…"),
            PlaybackStatus.Ended => LocalizationService.Instance.T("Zakończono odtwarzanie"),
            PlaybackStatus.Error => LocalizationService.Instance.T("Błąd"),
            _ => LocalizationService.Instance.T("Gotowy")
        };
        if (status is PlaybackStatus.Playing)
        {
            _historyTimer.Start();
        }
        else
        {
            _historyTimer.Stop();
        }
    }

    private void SetBusy(bool busy, string? text = null)
    {
        IsBusy = busy;
        if (!string.IsNullOrWhiteSpace(text)) BusyText = text!;
    }

    private static string? NormalizeColor(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = value.Trim();
        if (!text.StartsWith('#')) text = "#" + text;
        if (text.Length == 7)
        {
            text = "#FF" + text[1..];
        }

        if (text.Length != 9)
        {
            return null;
        }

        for (var i = 1; i < text.Length; i++)
        {
            if (!Uri.IsHexDigit(text[i])) return null;
        }

        return text.ToUpperInvariant();
    }

    public void ToggleSidePanel() => IsSidePanelOpen = !IsSidePanelOpen;

    public void OpenPanel(int index)
    {
        SelectedPanelIndex = index;
        IsSidePanelOpen = true;
    }

    public void ToggleFullscreen()
    {
        if (IsMiniPlayer)
        {
            IsMiniPlayer = false;
        }

        IsFullscreen = !IsFullscreen;
    }

    public void ExitFullscreen()
    {
        if (IsFullscreen) IsFullscreen = false;
    }

    public void ToggleMiniPlayer()
    {
        if (IsFullscreen) IsFullscreen = false;
        IsMiniPlayer = !IsMiniPlayer;
    }

    public void ToggleAlwaysOnTop() => AlwaysOnTop = !AlwaysOnTop;

    public void CycleRepeatMode()
    {
        RepeatMode = RepeatMode switch
        {
            RepeatMode.None => RepeatMode.All,
            RepeatMode.All => RepeatMode.One,
            _ => RepeatMode.None
        };

        ShowToast(RepeatMode switch
        {
            RepeatMode.All => LocalizationService.Instance.T("Powtarzanie: cała playlista"),
            RepeatMode.One => LocalizationService.Instance.T("Powtarzanie: bieżący materiał"),
            _ => LocalizationService.Instance.T("Powtarzanie: wyłączone")
        }, osd: false);
    }

    /// <summary>Materiał, który aktualnie wyznacza pozycję w playliście.</summary>
    private PlaylistItem? EffectiveCurrentItem =>
        _currentIndex >= 0 && _currentIndex < Playlist.Count
            ? Playlist[_currentIndex]
            : SelectedPlaylistItem;

    private void InitializePlaybackModeState()
    {
        var current = EffectiveCurrentItem?.Path;
        _playbackHistory.Reset(current);
        if (IsShuffle)
        {
            _shuffleQueue.Reset(Playlist.Select(item => item.Path), current);
        }
        else
        {
            _shuffleQueue.Clear();
        }
    }

    private void ResetShuffleState()
    {
        var current = EffectiveCurrentItem?.Path;
        _playbackHistory.Reset(current);
        _shuffleQueue.Reset(Playlist.Select(item => item.Path), current);
    }

    private void SyncShuffleQueue()
    {
        if (!IsShuffle) return;
        _shuffleQueue.Sync(Playlist.Select(item => item.Path), EffectiveCurrentItem?.Path);
    }

    private int FindPlaylistIndex(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return -1;
        }

        for (var i = 0; i < Playlist.Count; i++)
        {
            if (string.Equals(Playlist[i].Path, path, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Indeks pozycji, która aktualnie wyznacza nawigację playlisty.</summary>
    private int EffectiveCurrentIndex
    {
        get
        {
            if (_currentIndex >= 0 && _currentIndex < Playlist.Count)
            {
                return _currentIndex;
            }

            var path = _currentPath ?? SelectedPlaylistItem?.Path;
            return string.IsNullOrWhiteSpace(path) ? -1 : FindPlaylistIndex(path);
        }
    }

    /// <summary>
    /// Przechodzi po playliście od wskazanego indeksu, pomijając brakujące pliki.
    /// <paramref name="allowWrap"/> decyduje, czy po końcu wracamy na początek.
    /// </summary>
    private int? ResolvePlayableIndex(int? startIndex, int direction, bool allowWrap)
    {
        if (startIndex is null || Playlist.Count == 0 || direction == 0)
        {
            return null;
        }

        var count = Playlist.Count;
        var index = startIndex.Value;
        for (var step = 0; step < count; step++)
        {
            if (index >= 0 && index < count)
            {
                var item = Playlist[index];
                if (!item.IsMissing && File.Exists(item.Path))
                {
                    return index;
                }

                item.IsMissing = true;
            }

            index += direction;
            if (index < 0 || index >= count)
            {
                if (!allowWrap)
                {
                    return null;
                }

                index = direction > 0 ? 0 : count - 1;
            }
        }

        return null;
    }

    /// <summary>
    /// Bierze kolejną pozycję z worka losowego. Gdy worek się wyczerpie i
    /// zapętlenie całej playlisty jest aktywne, worek jest uzupełniany bez
    /// bieżącego materiału (brak natychmiastowej powtórki).
    /// </summary>
    private int? TakeShuffleIndex(int currentIndex, bool refillWhenExhausted)
    {
        if (Playlist.Count == 0) return null;

        var currentPath = currentIndex >= 0 && currentIndex < Playlist.Count
            ? Playlist[currentIndex].Path
            : EffectiveCurrentItem?.Path;

        _shuffleQueue.Sync(Playlist.Select(item => item.Path), currentPath);
        if (currentPath is not null) _shuffleQueue.Remove(currentPath);

        for (var guard = 0; guard < Playlist.Count + 2; guard++)
        {
            if (_shuffleQueue.TryTake(out var path) && !string.IsNullOrWhiteSpace(path))
            {
                var index = FindPlaylistIndex(path);
                if (index < 0) continue;

                var item = Playlist[index];
                if (item.IsMissing || !File.Exists(item.Path))
                {
                    item.IsMissing = true;
                    continue;
                }

                return index;
            }

            if (!refillWhenExhausted) return null;

            _shuffleQueue.Reset(Playlist.Select(item => item.Path), currentPath);
            if (_shuffleQueue.Count == 0) return null;
        }

        return null;
    }

    private async Task<bool> TryPlayHistoryForwardAsync()
    {
        while (_playbackHistory.CanGoForward)
        {
            var path = _playbackHistory.MoveForward();
            if (await PlayHistoryEntryAsync(path)) return true;
        }

        return false;
    }

    private async Task<bool> TryPlayHistoryBackAsync()
    {
        while (_playbackHistory.CanGoBack)
        {
            var path = _playbackHistory.MoveBack();
            if (await PlayHistoryEntryAsync(path)) return true;
        }

        return false;
    }

    private async Task<bool> PlayHistoryEntryAsync(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var index = FindPlaylistIndex(path);
        if (index < 0) return false;

        var item = Playlist[index];
        if (item.IsMissing || !File.Exists(item.Path))
        {
            item.IsMissing = true;
            _playbackHistory.Remove(item.Path);
            _shuffleQueue.Remove(item.Path);
            return false;
        }

        return await PlayIndexAsync(index, updateNavigationHistory: false);
    }

    private async Task ApplyLoopModeAsync()
    {
        if (_engine is not { IsRunning: true }) return;
        try
        {
            await _engine.SetLoopFileAsync(RepeatMode == RepeatMode.One);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się ustawić trybu powtarzania w mpv: {ex.Message}");
        }
    }

    public void RequestSettings() => SettingsRequested?.Invoke(this, EventArgs.Empty);

    private void SaveCurrentPosition()
    {
        if (!TryCapturePosition(out var path, out var title, out var position, out var duration))
        {
            return;
        }

        _ = Task.Run(() => SavePositionCoreAsync(path, title, position, duration));
    }

    private Task SaveCurrentPositionAsync()
    {
        return TryCapturePosition(out var path, out var title, out var position, out var duration)
            ? SavePositionCoreAsync(path, title, position, duration)
            : Task.CompletedTask;
    }

    private bool TryCapturePosition(
        out string path,
        out string title,
        out double position,
        out double duration)
    {
        path = _currentPath ?? string.Empty;
        title = Title;
        position = Position;
        duration = Duration;
        return _currentPath is not null && Duration > 0 && Position > 1;
    }

    private async Task SavePositionCoreAsync(string path, string title, double position, double duration)
    {
        try
        {
            await _services.History.SavePositionAsync(path, title, position, duration).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się zapisać pozycji odtwarzania: {ex.Message}");
        }
    }

    public void SaveState()
    {
        if (_closing) return;
        var s = _services.Settings;
        s.Volume = Volume;
        s.Muted = Muted;
        s.Speed = Speed;
        s.AudioDelaySeconds = AudioDelaySeconds;
        s.VideoBrightness = Brightness;
        s.VideoContrast = Contrast;
        s.VideoSaturation = Saturation;
        s.VideoGamma = Gamma;
        s.VideoSharpen = Sharpen;
        s.VideoZoomLog2 = ZoomLog2;
        s.VideoAspectRatio = SelectedAspectRatio?.Value ?? "no";
        s.Deinterlace = Deinterlace;
        s.SubtitleFontSize = SubtitleFontSize;
        s.SubtitlePosition = SubtitlePosition;
        s.SubtitleDelayMs = (int)Math.Round(SubtitleDelaySeconds * 1000);
        s.SubtitleColor = SubtitleColor;
        s.SubtitlesVisible = SubtitlesVisible;
        s.EqEnabled = EqEnabled;
        s.EqPreampDb = EqPreamp;
        s.EqPresetName = SelectedEqPreset?.Name ?? "Własny";
        s.EqGains = EqBands.Select(b => b.Gain).ToArray();
        s.EqFrequencies = EqBands.Select(b => b.Frequency).ToArray();
        s.ShowSidePanel = IsSidePanelOpen;
        s.SelectedPanel = (SidePanelKind)SelectedPanelIndex;
        s.AlwaysOnTop = AlwaysOnTop;
        s.MiniPlayer = IsMiniPlayer;
        s.Shuffle = IsShuffle;
        s.RepeatMode = RepeatMode;
        _services.SaveSettings();
    }

    public void UpdateWindowState(double width, double height, double left, double top, bool maximized)
    {
        var s = _services.Settings;
        if (!maximized)
        {
            s.WindowWidth = Math.Max(900, width);
            s.WindowHeight = Math.Max(560, height);
            s.WindowLeft = left;
            s.WindowTop = top;
        }

        s.WindowMaximized = maximized;
        ScheduleSave();
    }

    private void UpdatePerformanceStats()
    {
        try
        {
            // Sumujemy aplikację i procesy potomne (mpv, whisper, FFmpeg), żeby pasek
            // stanu pokazywał jedno, rzeczywiste zużycie całego Lumen Playera.
            var (cpuTime, workingSet) = ProcessTreeUsage.Sample();
            var now = DateTime.UtcNow;
            if (_lastCpuSample != DateTime.MinValue)
            {
                var elapsed = (now - _lastCpuSample).TotalSeconds;
                if (elapsed > 0.1)
                {
                    var delta = (cpuTime - _lastCpuTime).TotalSeconds;
                    var percent = Math.Max(0, delta / (elapsed * Environment.ProcessorCount) * 100);
                    CpuText = $"CPU {percent:0.0}%";
                }
            }

            _lastCpuSample = now;
            _lastCpuTime = cpuTime;
            MemoryText = $"RAM {workingSet / 1024.0 / 1024.0:0} MB";
        }
        catch
        {
            CpuText = "CPU —";
        }
    }

    private void UpdateVideoInfoText()
    {
        VideoInfoText = BuildVideoInfoText();
    }

    private void UpdateMetadata()
    {
        MetadataItems.Clear();
        if (MediaInfo is null) return;
        foreach (var pair in MediaInfo.Metadata.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
        {
            MetadataItems.Add(pair);
        }
    }

    public void Dispose()
    {
        _operationGate.Dispose();
    }
}
