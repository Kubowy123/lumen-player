using System.Windows.Input;
using LumenPlayer.App.Infrastructure;
using LumenPlayer.Core.Localization;
using LumenPlayer.Core.Models;
using LumenPlayer.Core.Transcription;
using LumenPlayer.Engine.Transcription;

namespace LumenPlayer.App.ViewModels;

/// <summary>
/// Wstępna transkrypcja całego materiału: przed odtwarzaniem powstaje gotowy
/// plik SRT, a odtwarzanie tylko go wyświetla. Dzięki temu whisper nie konkuruje
/// z dekodowaniem wideo i napisy nie mają opóźnienia.
/// </summary>
public sealed partial class MainViewModel
{
    private const string PreparedSubtitleTitle = "Lumen — napisy wstępne";

    private OfflineTranscriptionService? _preTranscription;
    private CancellationTokenSource? _preTranscriptionCancellation;
    private bool _isPreTranscribing;
    private bool _preTranscriptionIndeterminate;
    private double _preTranscriptionProgress;
    private string _preTranscriptionStatusText = LocalizationService.Instance.T("Gotowe do przygotowania");
    private string _preTranscriptionDetailText = LocalizationService.Instance.T("Napisy z całego materiału można przygotować przed odtwarzaniem.");
    private string _preTranscriptionPreview = string.Empty;
    private int _preTranscriptionSegmentCount;
    private string? _preSubtitlePath;
    private string? _preSubtitleMediaPath;

    public ICommand CancelPreTranscriptionCommand { get; private set; } = null!;
    public ICommand RebuildPreTranscriptionCommand { get; private set; } = null!;

    public bool IsPreTranscribing
    {
        get => _isPreTranscribing;
        private set
        {
            if (SetProperty(ref _isPreTranscribing, value))
            {
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public bool PreTranscriptionProgressIndeterminate
    {
        get => _preTranscriptionIndeterminate;
        private set => SetProperty(ref _preTranscriptionIndeterminate, value);
    }

    public double PreTranscriptionProgress
    {
        get => _preTranscriptionProgress;
        private set => SetProperty(ref _preTranscriptionProgress, value);
    }

    public string PreTranscriptionStatusText
    {
        get => _preTranscriptionStatusText;
        private set => SetProperty(ref _preTranscriptionStatusText, value);
    }

    public string PreTranscriptionDetailText
    {
        get => _preTranscriptionDetailText;
        private set => SetProperty(ref _preTranscriptionDetailText, value);
    }

    public string PreTranscriptionPreview
    {
        get => _preTranscriptionPreview;
        private set => SetProperty(ref _preTranscriptionPreview, value);
    }

    public int PreTranscriptionSegmentCount
    {
        get => _preTranscriptionSegmentCount;
        private set => SetProperty(ref _preTranscriptionSegmentCount, value);
    }

    private void InitializePreTranscription()
    {
        _preTranscription = new OfflineTranscriptionService(_logger);
        _preTranscription.StatusChanged += OnPreTranscriptionStatusChanged;

        CancelPreTranscriptionCommand = new RelayCommand(CancelPreTranscription, () => IsPreTranscribing);
        RebuildPreTranscriptionCommand = new AsyncRelayCommand(RebuildPreTranscriptionAsync);
    }

    private void OnPreTranscriptionStatusChanged(object? sender, OfflineTranscriptionStatus status)
    {
        Ui(() =>
        {
            IsPreTranscribing = status.IsWorking;
            PreTranscriptionProgress = status.Progress * 100;
            PreTranscriptionProgressIndeterminate = status.IsWorking && status.DurationSeconds <= 0;
            PreTranscriptionSegmentCount = status.SegmentCount;
            PreTranscriptionPreview = status.Preview;
            PreTranscriptionStatusText = status.State switch
            {
                OfflineTranscriptionState.Running => LocalizationService.Instance.T("Przygotowywanie napisów…"),
                OfflineTranscriptionState.Completed => LocalizationService.Instance.T("Napisy gotowe"),
                OfflineTranscriptionState.Cancelled => LocalizationService.Instance.T("Anulowano"),
                OfflineTranscriptionState.Error => LocalizationService.Instance.T("Błąd przygotowania"),
                _ => LocalizationService.Instance.T("Gotowe do przygotowania")
            };

            if (status.State == OfflineTranscriptionState.Error)
            {
                PreTranscriptionDetailText = status.Message ?? LocalizationService.Instance.T("Nie udało się przygotować napisów.");
            }
            else if (status.State == OfflineTranscriptionState.Cancelled)
            {
                PreTranscriptionDetailText = LocalizationService.Instance.T("Przygotowanie napisów zostało anulowane.");
            }
            else if (status.DurationSeconds > 0)
            {
                var percent = Math.Clamp(status.Progress * 100, 0, 100);
                PreTranscriptionDetailText =
                    $"{percent:0}% · {status.PositionSeconds:0} / {status.DurationSeconds:0} s · " +
                    LocalizationService.Instance.F("{0} fragmentów", status.SegmentCount);
            }
            else
            {
                PreTranscriptionDetailText = LocalizationService.Instance.F("{0} fragmentów", status.SegmentCount);
            }
        });
    }

    private void CancelPreTranscription()
    {
        try
        {
            _preTranscriptionCancellation?.Cancel();
        }
        catch
        {
            // Anulowanie nie może rzucać.
        }
    }

    private async Task RebuildPreTranscriptionAsync()
    {
        if (_currentPath is null || !HasMedia)
        {
            ShowToast(LocalizationService.Instance.T("Otwórz materiał, aby przygotować napisy."), osd: false);
            return;
        }

        var prepared = await TryPrepareSubtitlesBeforePlaybackAsync(
            _currentPath,
            force: true,
            showBusy: false);
        if (prepared)
        {
            ShowToast(LocalizationService.Instance.T("Napisy przygotowane i podpięte."));
        }
    }

    /// <summary>
    /// Próbuje przygotować napisy z całego materiału. Zwraca true, gdy gotowy
    /// plik SRT został podpięty jako ścieżka napisów. Błędy nie blokują odtwarzania.
    /// </summary>
    private async Task<bool> TryPrepareSubtitlesBeforePlaybackAsync(
        string path,
        bool force = false,
        bool showBusy = true)
    {
        if (!force && !Settings.PreTranscribeBeforePlayback)
        {
            return false;
        }

        if (!HasMedia || !string.Equals(_currentPath, path, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.Equals(_preSubtitleMediaPath, path, StringComparison.OrdinalIgnoreCase))
        {
            _preSubtitlePath = null;
            _preSubtitleMediaPath = null;
            PreTranscriptionStatusText = LocalizationService.Instance.T("Gotowe do przygotowania");
            PreTranscriptionDetailText = LocalizationService.Instance.T("Napisy z całego materiału można przygotować przed odtwarzaniem.");
            PreTranscriptionPreview = string.Empty;
            PreTranscriptionSegmentCount = 0;
            PreTranscriptionProgress = 0;
        }

        if (TranscriptionAudioTracks.Count == 0)
        {
            PreTranscriptionStatusText = LocalizationService.Instance.T("Brak dźwięku");
            PreTranscriptionDetailText = LocalizationService.Instance.T("Ten materiał nie zawiera ścieżki audio.");
            return false;
        }

        var model = _selectedTranscriptionModel;
        if (model is not { IsInstalled: true })
        {
            PreTranscriptionStatusText = LocalizationService.Instance.T("Brak modelu");
            PreTranscriptionDetailText = LocalizationService.Instance.T("Pobierz model whisper w panelu Napisy, aby przygotować napisy wcześniej.");
            return false;
        }

        var workerPath = TranscriptionRuntimeLocator.FindWhisperWorker();
        var ffmpegPath = TranscriptionRuntimeLocator.FindFfmpeg();
        if (workerPath is null || ffmpegPath is null)
        {
            PreTranscriptionStatusText = LocalizationService.Instance.T("Brak silnika");
            PreTranscriptionDetailText = LocalizationService.Instance.T("Nie znaleziono whisper.cpp lub ffmpeg — napisy zostaną przygotowane na żywo.");
            return false;
        }

        var outputPath = PreTranscriptionCache.BuildSubtitlePath(Paths.TranscriptionDirectory, path);
        if (!force && PreTranscriptionCache.IsFresh(outputPath, path))
        {
            _preSubtitlePath = outputPath;
            _preSubtitleMediaPath = path;
            _logger.Info($"Transkrypcja wstępna: użyto gotowych napisów {outputPath}.");
            var attached = await AttachPreparedSubtitleAsync(outputPath);
            PreTranscriptionStatusText = LocalizationService.Instance.T("Napisy gotowe");
            PreTranscriptionDetailText = attached
                ? LocalizationService.Instance.T("Użyto gotowych napisów zapisanych przy poprzednim otwarciu.")
                : LocalizationService.Instance.T("Gotowe napisy są zapisane, ale nie udało się ich podpiąć do odtwarzacza.");
            return attached;
        }

        if (_preTranscription is null || IsPreTranscribing)
        {
            return false;
        }

        var choice = _selectedTranscriptionAudio ?? TranscriptionAudioTracks.FirstOrDefault();
        var threads = Settings.TranscriptionThreads > 0
            ? Math.Clamp(Settings.TranscriptionThreads, 1, 16)
            : Math.Clamp(Environment.ProcessorCount / 2 - 1, 2, 6);

        var options = new OfflineTranscriptionOptions
        {
            MediaPath = path,
            FfmpegPath = ffmpegPath,
            WorkerPath = workerPath,
            ModelPath = model.Path,
            OutputPath = outputPath,
            FfmpegStreamIndex = choice?.FfIndex ?? -1,
            AudioOrdinal = choice?.Ordinal ?? 0,
            Language = TranscriptionLanguageCatalog.ToWhisperCode(SelectedTranscriptionLanguage.Code),
            Threads = threads,
            Priority = ParsePriority(Settings.TranscriptionPriority),
            DurationSeconds = Math.Max(0, Duration)
        };

        var cts = new CancellationTokenSource();
        _preTranscriptionCancellation = cts;
        IsPreTranscribing = true;
        PreTranscriptionStatusText = LocalizationService.Instance.T("Przygotowywanie napisów…");
        PreTranscriptionDetailText = LocalizationService.Instance.T("Analizowanie całego materiału przed odtwarzaniem.");
        PreTranscriptionProgress = 0;
        PreTranscriptionProgressIndeterminate = Duration <= 0;
        if (showBusy)
        {
            SetBusy(true, LocalizationService.Instance.T("Przygotowywanie napisów…"));
        }

        try
        {
            var result = await _preTranscription.RunAsync(options, cts.Token);
            if (!string.Equals(_currentPath, path, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (result.Success)
            {
                _preSubtitlePath = result.OutputPath;
                _preSubtitleMediaPath = path;
                var attached = await AttachPreparedSubtitleAsync(result.OutputPath);
                PreTranscriptionStatusText = LocalizationService.Instance.T("Napisy gotowe");
                PreTranscriptionDetailText = attached
                    ? LocalizationService.Instance.F("{0} fragmentów · napisy podpięte do odtwarzania.", result.SegmentCount)
                    : LocalizationService.Instance.F("{0} fragmentów · nie udało się podpiąć napisów.", result.SegmentCount);
                return attached;
            }

            if (result.Cancelled)
            {
                PreTranscriptionStatusText = LocalizationService.Instance.T("Anulowano");
                PreTranscriptionDetailText = LocalizationService.Instance.T("Odtwarzanie rozpocznie się bez gotowych napisów.");
            }
            else
            {
                PreTranscriptionStatusText = LocalizationService.Instance.T("Brak napisów");
                PreTranscriptionDetailText = result.Error ?? LocalizationService.Instance.T("Nie udało się przygotować napisów.");
            }

            return false;
        }
        catch (Exception ex)
        {
            _logger.Warn($"Transkrypcja wstępna: {ex.Message}");
            PreTranscriptionStatusText = LocalizationService.Instance.T("Błąd przygotowania");
            PreTranscriptionDetailText = ex.Message;
            return false;
        }
        finally
        {
            if (ReferenceEquals(_preTranscriptionCancellation, cts))
            {
                _preTranscriptionCancellation = null;
            }

            cts.Dispose();
            IsPreTranscribing = false;
            PreTranscriptionProgressIndeterminate = false;
        }
    }

    private async Task<bool> AttachPreparedSubtitleAsync(string subtitlePath)
    {
        if (_engine is not { IsRunning: true } || !File.Exists(subtitlePath))
        {
            return false;
        }

        try
        {
            var fileName = Path.GetFileName(subtitlePath);
            var tracks = await _engine.GetTracksAsync();
            var existing = tracks.FirstOrDefault(t =>
                t.Kind == TrackKind.Subtitle &&
                t.IsExternal &&
                (string.Equals(t.Title, PreparedSubtitleTitle, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(t.Title, fileName, StringComparison.OrdinalIgnoreCase)));
            if (existing is not null)
            {
                await _engine.SetSubtitleTrackAsync(existing.Id);
                await _engine.ReloadSubtitlesAsync();
            }
            else
            {
                var language = string.IsNullOrWhiteSpace(_preTranscription?.Status.Language)
                    ? (SelectedTranscriptionLanguage.IsAutomatic ? null : SelectedTranscriptionLanguage.Code)
                    : _preTranscription.Status.Language;
                await _engine.AddSubtitleAsync(
                    subtitlePath,
                    select: true,
                    title: PreparedSubtitleTitle,
                    language: language);
            }

            await RefreshSubtitleOptionsAsync(keepSelection: false);
            _logger.Info($"Transkrypcja wstępna: podpięto napisy {subtitlePath}.");
            return true;
        }
        catch (Exception ex)
        {
            _logger.Warn($"Transkrypcja wstępna: nie można podpiąć napisów: {ex.Message}");
            return false;
        }
    }

    private async Task StopPreTranscriptionAsync()
    {
        var cts = _preTranscriptionCancellation;
        if (cts is not null)
        {
            try
            {
                cts.Cancel();
            }
            catch
            {
                // ignore
            }
        }

        var service = _preTranscription;
        if (service is null || !service.IsRunning) return;

        // Dajemy chwilę na zwolnienie silnika, aby nowy materiał nie odbił się
        // od komunikatu „transkrypcja już trwa”.
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        try
        {
            await service.WaitForIdleAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            _logger.Warn("Transkrypcja wstępna: nie zakończyła się w czasie, przechodzę do nowego materiału.");
        }
    }

    private void ShutdownPreTranscription()
    {
        CancelPreTranscription();
        if (_preTranscription is not null)
        {
            _preTranscription.StatusChanged -= OnPreTranscriptionStatusChanged;
            _preTranscription = null;
        }
    }
}
