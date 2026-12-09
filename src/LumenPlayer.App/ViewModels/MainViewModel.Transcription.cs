using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Windows.Threading;
using LumenPlayer.App.Infrastructure;
using LumenPlayer.Core.Localization;
using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;
using LumenPlayer.Core.Transcription;
using LumenPlayer.Engine.Mpv;
using LumenPlayer.Engine.Transcription;
using Microsoft.Win32;

namespace LumenPlayer.App.ViewModels;

/// <summary>Wybór ścieżki audio do transkrypcji (niezależny od miksu odtwarzania).</summary>
public sealed class TranscriptionAudioChoice
{
    public required int TrackId { get; init; }
    public required int Ordinal { get; init; }
    public int? FfIndex { get; init; }
    public required string Display { get; init; }
    public override string ToString() => Display;
}

/// <summary>
/// Live Transcription: transkrypcja mowy z odtwarzanego materiału przez ffmpeg
/// i whisper.cpp, prezentowana jako osobna ścieżka napisów mpv.
/// </summary>
public sealed partial class MainViewModel
{
    private static readonly HttpClient ModelClient = new()
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    /// <summary>
    /// mpv nie przyjmuje pustego pliku napisów, więc nowa ścieżka Live Transcription
    /// dostaje poprawny, niewidoczny cue (zero-width space) do czasu pierwszego wyniku.
    /// </summary>
    private const string EmptySubtitleCue = "1\n00:00:00,000 --> 00:00:00,001\n\u200B\n\n";

    private LiveTranscriptionService? _transcription;
    private DispatcherTimer? _transcriptionTimer;

    private TranscriptionLanguage _selectedTranscriptionLanguage = TranscriptionLanguageCatalog.All[0];
    private TranscriptionModelInfo? _selectedTranscriptionModel;
    private TranscriptionAudioChoice? _selectedTranscriptionAudio;
    private bool _transcriptionAudioSuppressed;

    private bool _liveTranscriptionEnabled;
    private bool _transcriptionToggleSuppressed;
    private bool _transcriptionStarting;
    private bool _transcriptionActive;
    private bool _transcriptionBusy;
    private bool _transcriptionWarning;
    private string _transcriptionStatusText = LocalizationService.Instance.T("Wyłączona");
    private string _transcriptionDetailText = LocalizationService.Instance.T("Transkrypcja mowy z odtwarzanego materiału.");
    private string _transcriptionLagText = string.Empty;
    private string _transcriptionPreview = LocalizationService.Instance.T("Tekst pojawi się tutaj podczas odtwarzania.");
    private int _transcriptionSegmentCount;
    private int _transcriptionQueueLength;
    private double _transcriptionRealtimeFactor;

    private string _transcriptionModelHint = string.Empty;
    private bool _isTranscriptionModelMissing;
    private bool _isModelDownloading;
    private double _modelDownloadProgress;
    private string _modelDownloadText = string.Empty;

    private string? _liveSubtitlePath;
    private string? _liveSubtitleMediaPath;
    private int? _liveSubtitleTrackId;
    private bool _liveSubtitleAdded;
    private int? _liveSubtitlePreviousSid;
    private bool _transcriptionSrtDirty;

    public ObservableCollection<TranscriptionModelInfo> TranscriptionModels { get; } = [];
    public ObservableCollection<TranscriptionAudioChoice> TranscriptionAudioTracks { get; } = [];
    public IReadOnlyList<TranscriptionLanguage> TranscriptionLanguages => TranscriptionLanguageCatalog.All;

    // ---------------- Komendy ----------------

    public System.Windows.Input.ICommand ToggleTranscriptionCommand { get; private set; } = null!;
    public System.Windows.Input.ICommand StopTranscriptionCommand { get; private set; } = null!;
    public System.Windows.Input.ICommand SaveTranscriptionSrtCommand { get; private set; } = null!;
    public System.Windows.Input.ICommand SaveTranscriptionVttCommand { get; private set; } = null!;
    public System.Windows.Input.ICommand SaveTranscriptionTxtCommand { get; private set; } = null!;
    public System.Windows.Input.ICommand RefreshTranscriptionModelsCommand { get; private set; } = null!;
    public System.Windows.Input.ICommand DownloadTranscriptionModelCommand { get; private set; } = null!;
    public System.Windows.Input.ICommand OpenTranscriptionFolderCommand { get; private set; } = null!;
    public System.Windows.Input.ICommand OpenModelsFolderCommand { get; private set; } = null!;

    // ---------------- Właściwości ----------------

    public bool LiveTranscriptionEnabled
    {
        get => _liveTranscriptionEnabled;
        set
        {
            if (_liveTranscriptionEnabled == value) return;
            _liveTranscriptionEnabled = value;
            OnPropertyChanged();
            Settings.LiveTranscriptionEnabled = value;
            ScheduleSave();
            if (!_transcriptionToggleSuppressed)
            {
                Observe(ApplyTranscriptionEnabledAsync(value));
            }
        }
    }

    public bool IsTranscriptionActive
    {
        get => _transcriptionActive;
        private set => SetProperty(ref _transcriptionActive, value);
    }

    public bool IsTranscriptionBusy
    {
        get => _transcriptionBusy;
        private set => SetProperty(ref _transcriptionBusy, value);
    }

    public bool IsTranscriptionWarning
    {
        get => _transcriptionWarning;
        private set => SetProperty(ref _transcriptionWarning, value);
    }

    public string TranscriptionStatusText
    {
        get => _transcriptionStatusText;
        private set => SetProperty(ref _transcriptionStatusText, value);
    }

    public string TranscriptionDetailText
    {
        get => _transcriptionDetailText;
        private set => SetProperty(ref _transcriptionDetailText, value);
    }

    public string TranscriptionLagText
    {
        get => _transcriptionLagText;
        private set => SetProperty(ref _transcriptionLagText, value);
    }

    public string TranscriptionPreview
    {
        get => _transcriptionPreview;
        private set => SetProperty(ref _transcriptionPreview, value);
    }

    public int TranscriptionSegmentCount
    {
        get => _transcriptionSegmentCount;
        private set
        {
            if (SetProperty(ref _transcriptionSegmentCount, value))
            {
                OnPropertyChanged(nameof(TranscriptionSegmentCountText));
            }
        }
    }

    public string TranscriptionSegmentCountText =>
        _transcriptionSegmentCount == 0
            ? LocalizationService.Instance.T("brak fragmentów")
            : LocalizationService.Instance.F("{0} fragmentów", _transcriptionSegmentCount);

    public string TranscriptionRealtimeText =>
        _transcriptionRealtimeFactor <= 0
            ? string.Empty
            : $"whisper: {_transcriptionRealtimeFactor:0.00}× {LocalizationService.Instance.T("czasu mowy")}";

    public string TranscriptionModelHint
    {
        get => _transcriptionModelHint;
        private set => SetProperty(ref _transcriptionModelHint, value);
    }

    public bool IsTranscriptionModelMissing
    {
        get => _isTranscriptionModelMissing;
        private set => SetProperty(ref _isTranscriptionModelMissing, value);
    }

    public bool IsModelDownloading
    {
        get => _isModelDownloading;
        private set
        {
            if (SetProperty(ref _isModelDownloading, value))
            {
                OnPropertyChanged(nameof(CanDownloadTranscriptionModel));
            }
        }
    }

    public bool CanDownloadTranscriptionModel =>
        !_isModelDownloading && _isTranscriptionModelMissing && _selectedTranscriptionModel?.DownloadUrl is not null;

    public double ModelDownloadProgress
    {
        get => _modelDownloadProgress;
        private set => SetProperty(ref _modelDownloadProgress, value);
    }

    public string ModelDownloadText
    {
        get => _modelDownloadText;
        private set => SetProperty(ref _modelDownloadText, value);
    }

    public TranscriptionLanguage SelectedTranscriptionLanguage
    {
        get => _selectedTranscriptionLanguage;
        set
        {
            if (value is null || ReferenceEquals(value, _selectedTranscriptionLanguage)) return;
            _selectedTranscriptionLanguage = value;
            OnPropertyChanged();
            Settings.TranscriptionLanguage = value.Code;
            ScheduleSave();
            if (_transcription is { IsRunning: true })
            {
                Observe(_transcription.ChangeLanguageAsync(value.Code));
                TranscriptionDetailText = LocalizationService.Instance.F(
                    "Język: {0} · zmiana zastosowana od kolejnego fragmentu.",
                    value.DisplayLocalized);
            }
        }
    }

    public TranscriptionModelInfo? SelectedTranscriptionModel
    {
        get => _selectedTranscriptionModel;
        set
        {
            if (value is null || ReferenceEquals(value, _selectedTranscriptionModel)) return;
            _selectedTranscriptionModel = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanDownloadTranscriptionModel));
            Settings.TranscriptionModel = value.FileName;
            ScheduleSave();
            UpdateTranscriptionModelHint();
            if (_liveTranscriptionEnabled)
            {
                Observe(RestartTranscriptionForSettingsAsync());
            }
        }
    }

    public TranscriptionAudioChoice? SelectedTranscriptionAudio
    {
        get => _selectedTranscriptionAudio;
        set
        {
            if (value is null || ReferenceEquals(value, _selectedTranscriptionAudio)) return;
            _selectedTranscriptionAudio = value;
            OnPropertyChanged();
            Settings.TranscriptionAudioTrackId = value.TrackId;
            ScheduleSave();
            if (!_transcriptionAudioSuppressed && _liveTranscriptionEnabled && _transcription?.IsRunning == true)
            {
                Observe(RestartTranscriptionForSettingsAsync());
            }
        }
    }

    public string TranscriptionModelDirectory => Paths.ResolveModelsDirectory(Settings.TranscriptionModelDirectory);

    // ---------------- Inicjalizacja ----------------

    private void InitializeTranscription()
    {
        _transcription = new LiveTranscriptionService(_logger);
        _transcription.SegmentsChanged += OnTranscriptionSegmentsChanged;
        _transcription.StatusChanged += OnTranscriptionStatusChanged;
        _transcription.Failed += OnTranscriptionFailed;

        _transcriptionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _transcriptionTimer.Tick += OnTranscriptionTimerTick;

        _selectedTranscriptionLanguage =
            TranscriptionLanguageCatalog.Find(Settings.TranscriptionLanguage);

        RefreshTranscriptionModels(Settings.TranscriptionModel);
        _liveTranscriptionEnabled = Settings.LiveTranscriptionEnabled;

        ToggleTranscriptionCommand = new AsyncRelayCommand(ToggleTranscriptionAsync);
        StopTranscriptionCommand = new AsyncRelayCommand(() => SetTranscriptionEnabledAsync(false));
        SaveTranscriptionSrtCommand = new AsyncRelayCommand(() => SaveTranscriptionAsync(SubtitleFormat.Srt));
        SaveTranscriptionVttCommand = new AsyncRelayCommand(() => SaveTranscriptionAsync(SubtitleFormat.Vtt));
        SaveTranscriptionTxtCommand = new AsyncRelayCommand(() => SaveTranscriptionAsync(SubtitleFormat.Txt));
        RefreshTranscriptionModelsCommand = new RelayCommand(() => RefreshTranscriptionModels(Settings.TranscriptionModel));
        DownloadTranscriptionModelCommand = new AsyncRelayCommand(DownloadTranscriptionModelAsync);
        OpenTranscriptionFolderCommand = new RelayCommand(OpenTranscriptionFolder);
        OpenModelsFolderCommand = new RelayCommand(OpenModelsFolder);
    }

    private void RefreshTranscriptionModels(string? preferredFileName)
    {
        var directory = TranscriptionModelDirectory;
        IReadOnlyList<TranscriptionModelInfo> models;
        try
        {
            models = TranscriptionModelCatalog.Discover(directory, Paths.BundledModelsDirectory);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie można odczytać katalogu modeli: {ex.Message}");
            models = [];
        }

        TranscriptionModels.Clear();
        foreach (var model in models)
        {
            TranscriptionModels.Add(model);
        }

        var preferred = preferredFileName ?? Settings.TranscriptionModel;
        _selectedTranscriptionModel =
            TranscriptionModels.FirstOrDefault(m => m.IsInstalled &&
                                                    string.Equals(m.FileName, preferred, StringComparison.OrdinalIgnoreCase))
            ?? TranscriptionModels.FirstOrDefault(m => m.IsInstalled)
            ?? TranscriptionModels.FirstOrDefault(m => string.Equals(m.FileName, preferred, StringComparison.OrdinalIgnoreCase))
            ?? TranscriptionModels.FirstOrDefault();

        OnPropertyChanged(nameof(SelectedTranscriptionModel));
        OnPropertyChanged(nameof(CanDownloadTranscriptionModel));
        UpdateTranscriptionModelHint();
    }

    private void UpdateTranscriptionModelHint()
    {
        var model = _selectedTranscriptionModel;
        if (model is null)
        {
            IsTranscriptionModelMissing = true;
            TranscriptionModelHint = $"Brak modeli whisper w folderze: {TranscriptionModelDirectory}";
            return;
        }

        if (model.IsInstalled)
        {
            IsTranscriptionModelMissing = false;
            TranscriptionModelHint = $"{model.Name} · {TranscriptionModelInfo.FormatSize(model.SizeBytes)} · gotowy";
        }
        else
        {
            IsTranscriptionModelMissing = true;
            TranscriptionModelHint = model.DownloadUrl is null
                ? $"Brak pliku modelu: {model.FileName}"
                : $"Model {model.Name} nie jest pobrany ({model.SizeText}).";
        }

        OnPropertyChanged(nameof(IsTranscriptionModelMissing));
        OnPropertyChanged(nameof(CanDownloadTranscriptionModel));
    }

    private void UpdateTranscriptionAudioChoices(IReadOnlyList<MediaTrackInfo> audioTracks)
    {
        var previousId = _selectedTranscriptionAudio?.TrackId ?? Settings.TranscriptionAudioTrackId;
        var options = new List<TranscriptionAudioChoice>(audioTracks.Count);
        for (var i = 0; i < audioTracks.Count; i++)
        {
            var track = audioTracks[i];
            var detail = string.Join(" · ", new[]
            {
                string.IsNullOrWhiteSpace(track.Language) ? null : track.Language!.ToUpperInvariant(),
                track.Codec,
                track.ChannelsDisplay
            }.Where(part => !string.IsNullOrWhiteSpace(part)));

            options.Add(new TranscriptionAudioChoice
            {
                TrackId = track.Id,
                Ordinal = i,
                FfIndex = track.FfIndex,
                Display = string.IsNullOrWhiteSpace(detail)
                    ? track.DisplayTitle
                    : $"{track.DisplayTitle} · {detail}"
            });
        }

        var selected = options.FirstOrDefault(o => o.TrackId == previousId)
                       ?? options.FirstOrDefault(o => audioTracks[o.Ordinal].IsDefault)
                       ?? options.FirstOrDefault();

        TranscriptionAudioTracks.Clear();
        foreach (var option in options)
        {
            TranscriptionAudioTracks.Add(option);
        }

        _transcriptionAudioSuppressed = true;
        _selectedTranscriptionAudio = selected;
        OnPropertyChanged(nameof(SelectedTranscriptionAudio));
        _transcriptionAudioSuppressed = false;
    }

    // ---------------- Włączanie / zatrzymywanie ----------------

    private async Task ToggleTranscriptionAsync()
    {
        if (_transcription?.IsRunning == true)
        {
            await SetTranscriptionEnabledAsync(false);
        }
        else
        {
            await SetTranscriptionEnabledAsync(true);
        }
    }

    private async Task SetTranscriptionEnabledAsync(bool enabled)
    {
        if (_liveTranscriptionEnabled == enabled)
        {
            await ApplyTranscriptionEnabledAsync(enabled);
            return;
        }

        _transcriptionToggleSuppressed = true;
        try
        {
            LiveTranscriptionEnabled = enabled;
        }
        finally
        {
            _transcriptionToggleSuppressed = false;
        }

        await ApplyTranscriptionEnabledAsync(enabled);
    }

    private async Task ApplyTranscriptionEnabledAsync(bool enabled)
    {
        if (enabled)
        {
            await StartLiveTranscriptionAsync();
        }
        else
        {
            await StopLiveTranscriptionSessionAsync(restoreSelection: true);
            TranscriptionStatusText = LocalizationService.Instance.T("Wyłączona");
            TranscriptionDetailText = LocalizationService.Instance.T("Transkrypcja mowy z odtwarzanego materiału.");
            TranscriptionLagText = string.Empty;
            IsTranscriptionWarning = false;
        }
    }

    private async Task StartLiveTranscriptionAsync()
    {
        if (_transcriptionStarting)
        {
            return;
        }

        if (_transcription is null || _currentPath is null || !HasMedia || _engine is not { IsRunning: true })
        {
            ShowToast(LocalizationService.Instance.T("Otwórz materiał, aby uruchomić transkrypcję."), osd: false);
            await SetTranscriptionEnabledSilentlyAsync(false);
            return;
        }

        var model = _selectedTranscriptionModel;
        if (model is not { IsInstalled: true })
        {
            UpdateTranscriptionModelHint();
            ShowToast(LocalizationService.Instance.T("Brak modelu whisper — pobierz model w panelu Napisy."), osd: false);
            await SetTranscriptionEnabledSilentlyAsync(false);
            return;
        }

        var workerPath = TranscriptionRuntimeLocator.FindWhisperWorker();
        if (workerPath is null)
        {
            TranscriptionStatusText = LocalizationService.Instance.T("Brak silnika");
            TranscriptionDetailText =
                LocalizationService.Instance.T("Nie znaleziono runtime\\whisper\\lumen-whisper.exe. Uruchom scripts/fetch-whisper.ps1.");
            ShowToast(LocalizationService.Instance.T("Brak silnika whisper.cpp."), osd: false);
            await SetTranscriptionEnabledSilentlyAsync(false);
            return;
        }

        var ffmpegPath = TranscriptionRuntimeLocator.FindFfmpeg();
        if (ffmpegPath is null)
        {
            TranscriptionStatusText = LocalizationService.Instance.T("Brak ffmpeg");
            TranscriptionDetailText =
                LocalizationService.Instance.T("Nie znaleziono ffmpeg.exe (runtime\\ffmpeg lub tools\\ffmpeg.exe).");
            ShowToast(LocalizationService.Instance.T("Brak ffmpeg do odczytu audio."), osd: false);
            await SetTranscriptionEnabledSilentlyAsync(false);
            return;
        }

        if (TranscriptionAudioTracks.Count == 0)
        {
            TranscriptionStatusText = LocalizationService.Instance.T("Brak ścieżki audio");
            TranscriptionDetailText = LocalizationService.Instance.T("Ten materiał nie zawiera dźwięku, więc nie ma czego transkrybować.");
            ShowToast(LocalizationService.Instance.T("Materiał nie ma ścieżki audio."), osd: false);
            await SetTranscriptionEnabledSilentlyAsync(false);
            return;
        }

        _transcriptionStarting = true;
        try
        {
            await StopLiveTranscriptionSessionAsync(restoreSelection: true);

            IsTranscriptionActive = true;
            TranscriptionStatusText = LocalizationService.Instance.T("Uruchamianie…");
            TranscriptionDetailText = LocalizationService.Instance.T("Wczytywanie modelu whisper…");
            TranscriptionLagText = string.Empty;
            IsTranscriptionWarning = false;

            if (_liveSubtitleMediaPath != _currentPath)
            {
                _liveSubtitleMediaPath = _currentPath;
                _liveSubtitleAdded = false;
                _liveSubtitleTrackId = null;
                _liveSubtitlePath = null;
            }

            await EnsureLiveSubtitleTrackAsync();

            var choice = _selectedTranscriptionAudio
                         ?? TranscriptionAudioTracks.FirstOrDefault();
            var audioOrdinal = choice?.Ordinal ?? 0;
            var ffIndex = choice?.FfIndex ?? -1;

            var startPosition = await _engine.GetTimePosAsync() ?? Math.Max(0, Position);

            var threads = Settings.TranscriptionThreads > 0
                ? Math.Clamp(Settings.TranscriptionThreads, 1, 16)
                : Math.Clamp(Environment.ProcessorCount / 2 - 1, 2, 6);

            var options = new LiveTranscriptionOptions
            {
                MediaPath = _currentPath,
                FfmpegPath = ffmpegPath,
                WorkerPath = workerPath,
                ModelPath = model.Path,
                FfmpegStreamIndex = ffIndex,
                AudioOrdinal = audioOrdinal,
                StartPosition = Math.Max(0, startPosition),
                Language = TranscriptionLanguageCatalog.ToWhisperCode(SelectedTranscriptionLanguage.Code),
                Threads = threads,
                EmitPartials = Settings.TranscriptionPartials,
                Priority = ParsePriority(Settings.TranscriptionPriority)
            };

            await _transcription.StartAsync(options, GetPlaybackSnapshot);
            _transcriptionTimer?.Start();
            TranscriptionStatusText = LocalizationService.Instance.T("Nasłuchiwanie…");
            TranscriptionDetailText = LocalizationService.Instance.F(
                "Model: {0} · język: {1}",
                LocalizationService.Instance.T(model.Name),
                SelectedTranscriptionLanguage.DisplayLocalized);
            ShowToast(LocalizationService.Instance.T("Live Transcription włączona"));
        }
        catch (Exception ex)
        {
            _logger.Error("Live Transcription: nie udało się uruchomić.", ex);
            TranscriptionStatusText = LocalizationService.Instance.T("Błąd");
            TranscriptionDetailText = ex.Message;
            IsTranscriptionActive = false;
            IsTranscriptionWarning = true;
            ShowToast(LocalizationService.Instance.F("Nie udało się uruchomić transkrypcji: {0}", ex.Message), osd: false);
            await SetTranscriptionEnabledSilentlyAsync(false);
        }
        finally
        {
            _transcriptionStarting = false;
        }
    }

    private async Task SetTranscriptionEnabledSilentlyAsync(bool enabled)
    {
        _transcriptionToggleSuppressed = true;
        try
        {
            LiveTranscriptionEnabled = enabled;
        }
        finally
        {
            _transcriptionToggleSuppressed = false;
        }

        Settings.LiveTranscriptionEnabled = enabled;
        ScheduleSave();
        await Task.CompletedTask;
    }

    private async Task StopLiveTranscriptionSessionAsync(bool restoreSelection)
    {
        _transcriptionTimer?.Stop();
        _transcriptionSrtDirty = false;

        if (_transcription is not null)
        {
            try
            {
                await _transcription.StopAsync();
            }
            catch (Exception ex)
            {
                _logger.Warn($"Live Transcription: błąd zatrzymywania: {ex.Message}");
            }
        }

        if (restoreSelection && _liveSubtitleAdded && _engine is { IsRunning: true })
        {
            try
            {
                await _engine.SetSubtitleTrackAsync(_liveSubtitlePreviousSid);
                await RefreshSubtitleOptionsAsync(keepSelection: false);
            }
            catch (Exception ex)
            {
                _logger.Warn($"Live Transcription: nie można przywrócić napisów: {ex.Message}");
            }
        }

        _liveSubtitleAdded = false;
        IsTranscriptionActive = false;
        IsTranscriptionBusy = false;
    }

    private async Task RestartTranscriptionForSettingsAsync()
    {
        if (!_liveTranscriptionEnabled) return;
        await StartLiveTranscriptionAsync();
    }

    /// <summary>Wywoływane przy otwarciu nowego materiału.</summary>
    /// <param name="allowLive">
    /// False, gdy napisy zostały już przygotowane offline — wtedy nie uruchamiamy
    /// drugiej transkrypcji na żywo, żeby odtwarzanie pozostało lekkie.
    /// </param>
    private async Task StartTranscriptionForCurrentMediaAsync(bool allowLive = true)
    {
        _transcriptionAudioSuppressed = true;
        try
        {
            await StopLiveTranscriptionSessionAsync(restoreSelection: false);
            _liveSubtitlePath = null;
            _liveSubtitleMediaPath = null;
            _liveSubtitleAdded = false;
            TranscriptionPreview = LocalizationService.Instance.T("Tekst pojawi się tutaj podczas odtwarzania.");
            TranscriptionSegmentCount = 0;
            _transcriptionRealtimeFactor = 0;
            OnPropertyChanged(nameof(TranscriptionRealtimeText));
        }
        finally
        {
            _transcriptionAudioSuppressed = false;
        }

        if (!allowLive || !_liveTranscriptionEnabled) return;
        await StartLiveTranscriptionAsync();
    }

    /// <summary>Wywoływane przy zatrzymaniu odtwarzania (bez zmiany ustawienia).</summary>
    private async Task StopTranscriptionForPlaybackStopAsync()
    {
        if (_transcription is null) return;
        await StopLiveTranscriptionSessionAsync(restoreSelection: true);
        if (_liveTranscriptionEnabled)
        {
            TranscriptionStatusText = LocalizationService.Instance.T("Oczekiwanie na materiał");
            TranscriptionDetailText = LocalizationService.Instance.T("Transkrypcja wznowi się po otwarciu materiału.");
        }
    }

    public async Task ShutdownTranscriptionAsync()
    {
        _transcriptionTimer?.Stop();
        _transcriptionTimer = null;
        if (_transcription is not null)
        {
            _transcription.SegmentsChanged -= OnTranscriptionSegmentsChanged;
            _transcription.StatusChanged -= OnTranscriptionStatusChanged;
            _transcription.Failed -= OnTranscriptionFailed;
            try
            {
                await _transcription.DisposeAsync();
            }
            catch
            {
                // Zamknięcie nie może rzucać.
            }

            _transcription = null;
        }
    }

    private static ProcessPriorityClass ParsePriority(string? value) =>
        Enum.TryParse<ProcessPriorityClass>(value, ignoreCase: true, out var priority)
            ? priority
            : ProcessPriorityClass.BelowNormal;

    // ---------------- Napisy ----------------

    private async Task EnsureLiveSubtitleTrackAsync()
    {
        if (_engine is not { IsRunning: true }) return;

        if (_liveSubtitlePath is null)
        {
            var name = Path.GetFileNameWithoutExtension(_currentPath ?? "materiał");
            foreach (var invalid in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(invalid, '_');
            }

            var directory = Paths.TranscriptionDirectory;
            Directory.CreateDirectory(directory);
            var fileName = $"{name}.live-{DateTime.Now:yyyyMMdd-HHmmss}.srt";
            _liveSubtitlePath = Path.Combine(directory, fileName);
        }

        try
        {
            WriteLiveSubtitleSeed(_liveSubtitlePath);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Live Transcription: nie można utworzyć pliku napisów: {ex.Message}");
            return;
        }

        if (_liveSubtitleAdded) return;

        try
        {
            // Ten sam materiał mógł już mieć dodaną ścieżkę (np. restart po zmianie ustawień).
            // mpv dla plików dodanych przez sub-add ustawia tytuł na nazwę pliku,
            // więc dopasowujemy także po nazwie pliku Live Transcription.
            var liveFileName = _liveSubtitlePath is null ? null : Path.GetFileName(_liveSubtitlePath);
            var tracks = await _engine.GetTracksAsync();
            var existing = tracks.FirstOrDefault(t =>
                t.Kind == TrackKind.Subtitle &&
                t.IsExternal &&
                (string.Equals(t.Title, "Live Transcription", StringComparison.OrdinalIgnoreCase) ||
                 (liveFileName is not null &&
                  string.Equals(t.Title, liveFileName, StringComparison.OrdinalIgnoreCase))));
            if (existing is not null)
            {
                _liveSubtitleTrackId = existing.Id;
                await _engine.SetSubtitleTrackAsync(existing.Id);
                _liveSubtitleAdded = true;
                await RefreshSubtitleOptionsAsync(keepSelection: false);
                return;
            }

            _liveSubtitlePreviousSid = MpvJson.ToInt(await _engine.GetPropertyAsync(MpvProperties.Sid));
            await _engine.AddSubtitleAsync(
                _liveSubtitlePath,
                select: true,
                title: "Live Transcription",
                language: SelectedTranscriptionLanguage.IsAutomatic ? null : SelectedTranscriptionLanguage.Code);
            // mpv nie zwraca id z sub-add, więc odczytujemy aktualnie wybraną ścieżkę.
            _liveSubtitleTrackId = MpvJson.ToInt(await _engine.GetPropertyAsync(MpvProperties.Sid));
            _logger.Info($"Live Transcription: id ścieżki napisów mpv = {(_liveSubtitleTrackId?.ToString() ?? "null")}.");
            _liveSubtitleAdded = true;
            await RefreshSubtitleOptionsAsync(keepSelection: false);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Live Transcription: nie można dodać napisów do mpv: {ex.Message}");
            ShowToast(LocalizationService.Instance.T("Nie udało się dodać napisów Live Transcription."), osd: false);
        }
    }

    private void OnTranscriptionSegmentsChanged(object? sender, TranscriptSnapshot snapshot)
    {
        Ui(() =>
        {
            TranscriptionSegmentCount = snapshot.FinalCount;
            TranscriptionPreview = BuildTranscriptionPreview(snapshot);
            _transcriptionSrtDirty = true;
        });
    }

    private static string BuildTranscriptionPreview(TranscriptSnapshot snapshot)
    {
        var parts = new List<string>(3);
        var finals = snapshot.Segments;
        var start = Math.Max(0, finals.Count - 2);
        for (var i = start; i < finals.Count; i++)
        {
            var text = TranscriptText.Clean(finals[i].Text);
            if (text.Length > 0) parts.Add(text);
        }

        if (snapshot.Partial is { } partial)
        {
            var text = TranscriptText.Clean(partial.Text);
            if (text.Length > 0) parts.Add(text);
        }

        return parts.Count == 0
            ? LocalizationService.Instance.T("Nasłuchiwanie mowy…")
            : string.Join(' ', parts);
    }

    private void OnTranscriptionStatusChanged(object? sender, LiveTranscriptionStatus status)
    {
        Ui(() => ApplyTranscriptionStatus(status));
    }

    private void ApplyTranscriptionStatus(LiveTranscriptionStatus status)
    {
        IsTranscriptionActive = status.State is LiveTranscriptionState.Starting or LiveTranscriptionState.Running;
        IsTranscriptionBusy = status.IsWorking;
        _transcriptionQueueLength = status.QueueLength;
        _transcriptionRealtimeFactor = status.RealtimeFactor;
        OnPropertyChanged(nameof(TranscriptionRealtimeText));

        TranscriptionStatusText = status.State switch
        {
            LiveTranscriptionState.Starting => LocalizationService.Instance.T("Uruchamianie…"),
            LiveTranscriptionState.Running => status.IsWorking
                ? LocalizationService.Instance.T("Analiza mowy…")
                : LocalizationService.Instance.T("Nasłuchiwanie…"),
            LiveTranscriptionState.Completed => LocalizationService.Instance.T("Zakończono materiał"),
            LiveTranscriptionState.Error => LocalizationService.Instance.T("Błąd transkrypcji"),
            _ => LocalizationService.Instance.T("Wyłączona")
        };

        if (status.State == LiveTranscriptionState.Completed)
        {
            // Ostatnie fragmenty mogą dojść tuż przed zakończeniem — dopisz je od razu,
            // żeby plik SRT był kompletny także po zakończeniu odtwarzania.
            WriteLiveSubtitleFile();
        }

        if (status.State == LiveTranscriptionState.Error)
        {
            IsTranscriptionWarning = true;
            TranscriptionDetailText = status.Message ?? LocalizationService.Instance.T("Transkrypcja została zatrzymana.");
            TranscriptionLagText = string.Empty;
            return;
        }

        var language = string.IsNullOrWhiteSpace(status.Language)
            ? SelectedTranscriptionLanguage.DisplayLocalized
            : TranscriptionLanguageCatalog.DisplayName(status.Language);

        var detail = new StringBuilder();
        detail.Append(LocalizationService.Instance.T("Język: ")).Append(language);
        detail.Append(" · ").Append(TranscriptionSegmentCountText);
        if (status.State is LiveTranscriptionState.Running or LiveTranscriptionState.Starting)
        {
            detail.Append(LocalizationService.Instance.T(" · kolejka: ")).Append(status.QueueLength);
            if (status.DroppedWindows > 0)
            {
                detail.Append(LocalizationService.Instance.T(" · pominięte: ")).Append(status.DroppedWindows);
            }
        }

        TranscriptionDetailText = detail.ToString();

        var lag = status.LagSeconds;
        var lagVisible = status.State == LiveTranscriptionState.Running && lag >= 1.0;
        IsTranscriptionWarning = lagVisible && lag >= 4.0;
        TranscriptionLagText = lagVisible
            ? LocalizationService.Instance.F("Opóźnienie napisów: {0:0.0} s", lag) +
              (lag >= 4.0 ? LocalizationService.Instance.T(" — analiza nie nadąża") : string.Empty)
            : string.Empty;
    }

    private void OnTranscriptionFailed(object? sender, string message)
    {
        Ui(() =>
        {
            TranscriptionStatusText = LocalizationService.Instance.T("Błąd transkrypcji");
            TranscriptionDetailText = message;
            IsTranscriptionWarning = true;
            IsTranscriptionActive = false;
            ShowToast(LocalizationService.Instance.F("Transkrypcja zatrzymana: {0}", message), osd: false);
        });
    }

    private void OnTranscriptionTimerTick(object? sender, EventArgs e)
    {
        if (!_transcriptionSrtDirty) return;
        _transcriptionSrtDirty = false;
        WriteLiveSubtitleFile();
    }

    private void WriteLiveSubtitleFile()
    {
        if (_liveSubtitlePath is null || _transcription is null) return;

        try
        {
            var snapshot = _transcription.Snapshot;
            var content = SubtitleExporter.Serialize(snapshot.ToDisplaySegments(), SubtitleFormat.Srt);
            if (string.IsNullOrEmpty(content))
            {
                content = EmptySubtitleCue;
            }

            File.WriteAllText(_liveSubtitlePath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            // Po zakończeniu materiału mpv nie może już przeładować napisów
            // („Cannot reload while not initialized”) — plik i tak jest już zapisany.
            if (_liveSubtitleAdded &&
                _engine is { IsRunning: true } &&
                Status is PlaybackStatus.Playing or PlaybackStatus.Paused)
            {
                Observe(_engine.ReloadSubtitlesAsync());
            }
        }
        catch (Exception ex)
        {
            _logger.Warn($"Live Transcription: nie można zapisać napisów: {ex.Message}");
        }
    }

    private static void WriteLiveSubtitleSeed(string path)
    {
        File.WriteAllText(path, EmptySubtitleCue, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    // ---------------- Eksport ----------------

    private async Task SaveTranscriptionAsync(SubtitleFormat format)
    {
        var snapshot = _transcription?.Snapshot ?? TranscriptSnapshot.Empty;
        if (snapshot.Segments.Count == 0)
        {
            ShowToast(LocalizationService.Instance.T("Brak rozpoznanego tekstu do zapisania."), osd: false);
            return;
        }

        var extension = SubtitleExporter.DefaultExtension(format);
        var baseName = Path.GetFileNameWithoutExtension(_currentPath ?? "transkrypcja");
        var dialog = new SaveFileDialog
        {
            Title = LocalizationService.Instance.T("Zapisz transkrypcję"),
            Filter = format switch
            {
                SubtitleFormat.Srt => LocalizationService.Instance.T("Napisy SRT (*.srt)|*.srt"),
                SubtitleFormat.Vtt => LocalizationService.Instance.T("Napisy WebVTT (*.vtt)|*.vtt"),
                _ => LocalizationService.Instance.T("Tekst (*.txt)|*.txt")
            },
            DefaultExt = extension.TrimStart('.'),
            AddExtension = true,
            FileName = $"{baseName} — transkrypcja{extension}",
            InitialDirectory = _currentPath is not null
                ? Path.GetDirectoryName(_currentPath) ?? Paths.TranscriptionDirectory
                : Paths.TranscriptionDirectory
        };

        if (dialog.ShowDialog() != true) return;

        try
        {
            SubtitleExporter.Save(dialog.FileName, snapshot.Segments, format);
            ShowToast(LocalizationService.Instance.F("Zapisano transkrypcję: {0}", Path.GetFileName(dialog.FileName)));
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się zapisać transkrypcji.", ex);
            ShowToast(LocalizationService.Instance.F("Nie udało się zapisać: {0}", ex.Message), osd: false);
        }

        await Task.CompletedTask;
    }

    // ---------------- Modele ----------------

    private async Task DownloadTranscriptionModelAsync()
    {
        var model = _selectedTranscriptionModel;
        if (model?.DownloadUrl is null)
        {
            ShowToast("Ten model nie ma znanego adresu pobierania.", osd: false);
            return;
        }

        if (model.IsInstalled)
        {
            ShowToast(LocalizationService.Instance.T("Model jest już pobrany."));
            return;
        }

        var directory = TranscriptionModelDirectory;
        Directory.CreateDirectory(directory);
        var target = Path.Combine(directory, model.FileName);
        var temporary = target + ".part";

        IsModelDownloading = true;
        ModelDownloadProgress = 0;
        ModelDownloadText = LocalizationService.Instance.T("Łączenie…");
        try
        {
            using var response = await ModelClient.GetAsync(
                model.DownloadUrl,
                HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            var total = response.Content.Headers.ContentLength ?? model.ApproximateBytes ?? 0;
            await using var source = await response.Content.ReadAsStreamAsync();
            await using var destination = new FileStream(
                temporary,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                64 * 1024,
                useAsync: true);

            var buffer = new byte[64 * 1024];
            long received = 0;
            int read;
            while ((read = await source.ReadAsync(buffer)) > 0)
            {
                await destination.WriteAsync(buffer.AsMemory(0, read));
                received += read;
                var progress = total > 0 ? (double)received / total : 0;
                var receivedText = TranscriptionModelInfo.FormatSize(received);
                var totalText = total > 0 ? TranscriptionModelInfo.FormatSize(total) : "?";
                Ui(() =>
                {
                    ModelDownloadProgress = Math.Clamp(progress * 100, 0, 100);
                    ModelDownloadText = $"{receivedText} / {totalText}";
                });
            }

            await destination.FlushAsync();
            destination.Close();
            File.Move(temporary, target, overwrite: true);
            Ui(() =>
            {
                RefreshTranscriptionModels(model.FileName);
                ShowToast(LocalizationService.Instance.F("Pobrano model {0}", LocalizationService.Instance.T(model.Name)));
            });
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się pobrać modelu whisper.", ex);
            try
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
            catch
            {
                // Plik tymczasowy można usunąć później.
            }

            Ui(() => ShowToast(LocalizationService.Instance.F("Nie udało się pobrać modelu: {0}", ex.Message), osd: false));
        }
        finally
        {
            Ui(() =>
            {
                IsModelDownloading = false;
                ModelDownloadText = string.Empty;
                ModelDownloadProgress = 0;
            });
        }
    }

    private void OpenTranscriptionFolder()
    {
        try
        {
            Directory.CreateDirectory(Paths.TranscriptionDirectory);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Paths.TranscriptionDirectory}\"")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie można otworzyć folderu transkrypcji: {ex.Message}");
        }
    }

    private void OpenModelsFolder()
    {
        try
        {
            var directory = TranscriptionModelDirectory;
            Directory.CreateDirectory(directory);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{directory}\"")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie można otworzyć folderu modeli: {ex.Message}");
        }
    }

    private PlaybackSnapshot GetPlaybackSnapshot() =>
        new(Position, !IsPlaying, Speed);
}
