using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using LumenPlayer.App.Infrastructure;
using LumenPlayer.Core.Localization;
using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;
using LumenPlayer.Core.Transcription;
using LumenPlayer.Engine.Mpv;
using Microsoft.Win32;

namespace LumenPlayer.App.ViewModels;

public sealed partial class MainViewModel
{
    private bool _subscriptionsAttached;

    /// <summary>Materiał doszedł do końca i mpv jest bezczynny (czeka na ponowne wczytanie).</summary>
    private bool _playbackCompleted;

    /// <summary>Punkt wybrany przewijaniem po zakończeniu materiału — od niego wznowi „Odtwórz”.</summary>
    private double? _endedSeekPosition;

    public async Task InitializeAsync(IntPtr videoHandle)
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        _videoHandle = videoHandle;

        if (_services.MpvPath is null)
        {
            SetEngineStatus("Brak pliku mpv.exe");
            SetStatus(PlaybackStatus.Error, LocalizationService.Instance.T("Nie znaleziono silnika mpv"));
            ShowToast(LocalizationService.Instance.T("Nie znaleziono mpv.exe — umieść go w folderze „mpv” obok aplikacji."), osd: false);
            return;
        }

        var started = await StartEngineAsync(forceSoftware: Settings.HardwareDecoding == HardwareDecodingMode.None);
        if (!started)
        {
            return;
        }

        RestorePlaylistSelection();
        await RefreshHistoryAsync();
        RefreshScreenshots();
        _statsTimer.Start();
        UpdatePerformanceStats();

        if (StartupFiles.Count == 1 && File.Exists(StartupFiles[0]))
        {
            await OpenPathAsync(StartupFiles[0]);
        }
        else if (StartupFiles.Count > 0)
        {
            await AddPathsAsync(StartupFiles, playFirst: true, replace: false);
        }
    }

    private static string MapHardware(HardwareDecodingMode mode) => mode switch
    {
        HardwareDecodingMode.AutoSafe => "auto-safe",
        HardwareDecodingMode.Auto => "auto",
        HardwareDecodingMode.D3D11Va => "d3d11va",
        HardwareDecodingMode.Dxva2 => "dxva2",
        _ => "no"
    };

    private async Task<bool> StartEngineAsync(bool forceSoftware)
    {
        if (_services.MpvPath is null)
        {
            return false;
        }

        try
        {
            var options = new MpvEngineOptions
            {
                MpvPath = _services.MpvPath,
                LogDirectory = _services.Paths.LogsDirectory,
                VideoWindowHandle = _videoHandle,
                HardwareDecoding = forceSoftware ? "no" : MapHardware(Settings.HardwareDecoding),
                Volume = Volume,
                Muted = Muted,
                Speed = Speed,
                PitchCorrection = Settings.PitchCorrection,
                ScreenshotDirectory = Settings.ScreenshotDirectory,
                CacheSeconds = 30
            };

            var engine = new MpvEngine(options, _logger);
            AttachEngineEvents(engine);
            await engine.StartAsync();
            _engine = engine;
            _engineSoftwareFallback = forceSoftware;
            await ApplyLoopModeAsync();
            SetEngineStatus(forceSoftware ? "mpv: dekodowanie programowe" : "mpv: gotowy");
            _logger.Info($"Silnik mpv gotowy (hwdec: {options.HardwareDecoding}).");
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się uruchomić silnika mpv.", ex);
            if (!forceSoftware)
            {
                SetEngineStatus("mpv: próba dekodowania programowego…");
                return await StartEngineAsync(forceSoftware: true);
            }

            SetEngineStatus("Silnik mpv niedostępny");
            SetStatus(PlaybackStatus.Error, LocalizationService.Instance.T("Silnik mpv nie działa"));
            ShowToast(LocalizationService.Instance.F("Nie można uruchomić mpv: {0}", ex.Message), osd: false);
            return false;
        }
    }

    private void AttachEngineEvents(MpvEngine engine)
    {
        if (_subscriptionsAttached)
        {
            return;
        }

        _subscriptionsAttached = true;
        engine.PropertyChanged += OnEnginePropertyChanged;
        engine.FileLoaded += OnEngineFileLoaded;
        engine.EndFile += OnEngineEndFile;
        engine.Crashed += OnEngineCrashed;
        engine.LogMessage += OnEngineLogMessage;
        engine.TracksChanged += OnEngineTracksChanged;
        engine.MediaInfoChanged += OnEngineMediaInfoChanged;
    }

    private void OnEngineMediaInfoChanged(object? sender, MediaInfo info)
    {
        if (!ReferenceEquals(sender, _engine)) return;
        Ui(() =>
        {
            if (!HasMedia) return;
            MediaInfo = info;
            UpdateMetadata();
            UpdateVideoInfoText();
        });
    }

    private void OnEngineTracksChanged(object? sender, IReadOnlyList<MediaTrackInfo> tracks)
    {
        if (!ReferenceEquals(sender, _engine)) return;
        Ui(() =>
        {
            if (!HasMedia || _changingFile) return;
            UpdateAudioSummary();
            // Lista ścieżek zmienia się m.in. po dodaniu napisów — odświeżamy panel.
            _ = RefreshSubtitleOptionsAsync(keepSelection: true);
        });
    }

    private void OnEngineLogMessage(object? sender, string message)
    {
        if (message.Contains("[error", StringComparison.OrdinalIgnoreCase))
        {
            _logger.Mpv("error", message);
        }
    }

    private void OnEnginePropertyChanged(object? sender, MpvPropertyEventArgs e)
    {
        if (!ReferenceEquals(sender, _engine)) return;

        switch (e.Name)
        {
            case MpvProperties.TimePos:
            case MpvProperties.PlaybackTime:
            {
                var value = MpvJson.ToDouble(e.Data);
                if (value is not null)
                {
                    Ui(() => ApplyPositionFromEngine(value.Value));
                }
                break;
            }
            case MpvProperties.Duration:
            {
                var value = MpvJson.ToDouble(e.Data);
                if (value is not null)
                {
                    Ui(() =>
                    {
                        Duration = value.Value;
                        if (MediaInfo is not null)
                        {
                            UpdateVideoInfoText();
                        }
                    });
                }
                break;
            }
            case MpvProperties.Pause:
            {
                var paused = MpvJson.ToBool(e.Data);
                Ui(() =>
                {
                    if (!HasMedia || _changingFile || paused is null) return;
                    SetStatus(paused.Value ? PlaybackStatus.Paused : PlaybackStatus.Playing);
                });
                break;
            }
            case MpvProperties.Volume:
            {
                var value = MpvJson.ToDouble(e.Data);
                if (value is not null)
                {
                    Ui(() => SetVolumeFromEngine(value.Value));
                }
                break;
            }
            case MpvProperties.Mute:
            {
                var value = MpvJson.ToBool(e.Data);
                if (value is not null)
                {
                    Ui(() => SetMuteFromEngine(value.Value));
                }
                break;
            }
            case MpvProperties.Speed:
            {
                var value = MpvJson.ToDouble(e.Data);
                if (value is not null)
                {
                    Ui(() => SetSpeedFromEngine(value.Value));
                }
                break;
            }
            case MpvProperties.PausedForCache:
            {
                var value = MpvJson.ToBool(e.Data) ?? false;
                Ui(() => IsBuffering = value);
                break;
            }
            case MpvProperties.AbLoopA:
            {
                var value = MpvJson.ToDouble(e.Data);
                Ui(() => SetAbPointFromEngine(true, value));
                break;
            }
            case MpvProperties.AbLoopB:
            {
                var value = MpvJson.ToDouble(e.Data);
                Ui(() => SetAbPointFromEngine(false, value));
                break;
            }
            case MpvProperties.SubVisibility:
            {
                var value = MpvJson.ToBool(e.Data);
                if (value is not null)
                {
                    Ui(() =>
                    {
                        if (_subtitlesVisible == value.Value) return;
                        _subtitlesVisible = value.Value;
                        OnPropertyChanged(nameof(SubtitlesVisible));
                        Settings.SubtitlesVisible = value.Value;
                    });
                }
                break;
            }
            case MpvProperties.SubText:
            {
                var value = MpvJson.ToStringValue(e.Data) ?? string.Empty;
                Ui(() => SubtitleOverlayText = value);
                break;
            }
            case MpvProperties.SubDelay:
            {
                var value = MpvJson.ToDouble(e.Data);
                if (value is not null)
                {
                    Ui(() =>
                    {
                        if (Math.Abs(_subtitleDelaySeconds - value.Value) < 0.001) return;
                        _subtitleDelaySeconds = value.Value;
                        OnPropertyChanged(nameof(SubtitleDelaySeconds));
                        OnPropertyChanged(nameof(SubtitleDelayText));
                    });
                }
                break;
            }
            case MpvProperties.SubFontSize:
            {
                var value = MpvJson.ToDouble(e.Data);
                if (value is not null)
                {
                    Ui(() =>
                    {
                        if (Math.Abs(_subtitleFontSize - value.Value) < 0.01) return;
                        _subtitleFontSize = value.Value;
                        OnPropertyChanged(nameof(SubtitleFontSize));
                        OnPropertyChanged(nameof(SubtitleFontSizeText));
                    });
                }
                break;
            }
            case MpvProperties.SubColor:
            {
                var value = MpvJson.ToStringValue(e.Data);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    Ui(() =>
                    {
                        _subtitleColor = value!;
                        OnPropertyChanged(nameof(SubtitleColor));
                    });
                }
                break;
            }
            case MpvProperties.SubPosition:
            {
                var value = MpvJson.ToDouble(e.Data);
                if (value is not null)
                {
                    Ui(() =>
                    {
                        if (Math.Abs(_subtitlePosition - value.Value) < 0.01) return;
                        _subtitlePosition = value.Value;
                        OnPropertyChanged(nameof(SubtitlePosition));
                        OnPropertyChanged(nameof(SubtitlePositionText));
                    });
                }
                break;
            }
            case MpvProperties.AudioDelay:
            {
                var value = MpvJson.ToDouble(e.Data);
                if (value is not null)
                {
                    Ui(() =>
                    {
                        if (Math.Abs(_audioDelaySeconds - value.Value) < 0.001) return;
                        _audioDelaySeconds = value.Value;
                        OnPropertyChanged(nameof(AudioDelaySeconds));
                        OnPropertyChanged(nameof(AudioDelayText));
                    });
                }
                break;
            }
            case MpvProperties.VideoZoom:
            {
                var value = MpvJson.ToDouble(e.Data);
                if (value is not null)
                {
                    Ui(() =>
                    {
                        if (Math.Abs(_zoomLog2 - value.Value) < 0.0005) return;
                        _zoomLog2 = value.Value;
                        OnPropertyChanged(nameof(ZoomLog2));
                        OnPropertyChanged(nameof(ZoomText));
                    });
                }
                break;
            }
            case MpvProperties.VideoPanX:
            {
                var value = MpvJson.ToDouble(e.Data);
                if (value is not null)
                {
                    Ui(() =>
                    {
                        if (Math.Abs(_panX - value.Value) < 0.0001) return;
                        _panX = value.Value;
                        OnPropertyChanged(nameof(PanX));
                    });
                }
                break;
            }
            case MpvProperties.VideoPanY:
            {
                var value = MpvJson.ToDouble(e.Data);
                if (value is not null)
                {
                    Ui(() =>
                    {
                        if (Math.Abs(_panY - value.Value) < 0.0001) return;
                        _panY = value.Value;
                        OnPropertyChanged(nameof(PanY));
                    });
                }
                break;
            }
            case MpvProperties.HwdecCurrent:
            {
                var value = MpvJson.ToStringValue(e.Data);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    Ui(() =>
                    {
                        var hw = value == "no" || string.IsNullOrWhiteSpace(value)
                            ? "dekoder programowy"
                            : value!;
                        if (MediaInfo is not null)
                        {
                            VideoInfoText = BuildVideoInfoText(hw);
                        }
                    });
                }
                break;
            }
        }
    }

    private void ApplyPositionFromEngine(double value)
    {
        if (_isSeeking || !HasMedia || _playbackCompleted) return;
        var now = DateTime.UtcNow;
        _position = Math.Max(0, value);
        if ((now - _lastPositionUi).TotalMilliseconds < 70)
        {
            return;
        }

        _lastPositionUi = now;
        OnPropertyChanged(nameof(Position));
        OnPropertyChanged(nameof(PositionText));
    }

    private void SetVolumeFromEngine(double value)
    {
        var clamped = Math.Clamp(Math.Round(value), 0, 130);
        if (Math.Abs(_volume - clamped) < 0.01) return;
        _volume = clamped;
        OnPropertyChanged(nameof(Volume));
        OnPropertyChanged(nameof(VolumeText));
        OnPropertyChanged(nameof(VolumeGlyph));
    }

    private void SetMuteFromEngine(bool value)
    {
        if (_muted == value) return;
        _muted = value;
        OnPropertyChanged(nameof(Muted));
        OnPropertyChanged(nameof(MuteGlyph));
        OnPropertyChanged(nameof(VolumeGlyph));
    }

    private void SetSpeedFromEngine(double value)
    {
        if (Math.Abs(_speed - value) < 0.001) return;
        _speed = value;
        OnPropertyChanged(nameof(Speed));
        OnPropertyChanged(nameof(SpeedText));
        OnPropertyChanged(nameof(SpeedSelection));
    }

    private void SetAbPointFromEngine(bool isStart, double? value)
    {
        if (isStart)
        {
            if (Nullable.Equals(_abStart, value)) return;
            _abStart = value;
        }
        else
        {
            if (Nullable.Equals(_abEnd, value)) return;
            _abEnd = value;
        }

        RaiseAbLoopProperties();
    }

    private void RaiseAbLoopProperties()
    {
        OnPropertyChanged(nameof(AbLoopStart));
        OnPropertyChanged(nameof(AbLoopEnd));
        OnPropertyChanged(nameof(IsAbLoopActive));
        OnPropertyChanged(nameof(AbLoopText));
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }

    private void OnEngineFileLoaded(object? sender, MpvFileLoadedEventArgs e)
    {
        if (!ReferenceEquals(sender, _engine)) return;
        _logger.Info($"Zdarzenie file-loaded: {e.Path ?? "(brak ścieżki)"}");
    }

    private void OnEngineEndFile(object? sender, MpvEndFileEventArgs e)
    {
        if (!ReferenceEquals(sender, _engine)) return;
        _logger.Info($"Zdarzenie end-file: reason={e.Reason ?? "(brak)"}, plik={e.Path ?? "(brak)"}");
        Ui(() => _ = ProcessEndFileAsync(e));
    }

    private async Task ProcessEndFileAsync(MpvEndFileEventArgs e)
    {
        if (_closing || _changingFile || _autoAdvanceSuppressed)
        {
            return;
        }

        if (e.IsError)
        {
            SetStatus(PlaybackStatus.Error, LocalizationService.Instance.F(
                "Błąd odtwarzania: {0}",
                e.Error ?? LocalizationService.Instance.T("nieznany")));
            ShowToast(LocalizationService.Instance.F(
                "Nie można odtworzyć pliku: {0}",
                e.Error ?? LocalizationService.Instance.T("nieznany błąd")));
            return;
        }

        if (!e.IsEof || !HasMedia)
        {
            return;
        }

        if (!Settings.AutoPlayNext && RepeatMode != RepeatMode.One)
        {
            _playbackCompleted = true;
            _endedSeekPosition = null;
            SetStatus(PlaybackStatus.Ended, LocalizationService.Instance.T("Zakończono odtwarzanie"));
            return;
        }

        if (_navigating)
        {
            return;
        }

        _navigating = true;
        await _operationGate.WaitAsync();
        try
        {
            if (_closing) return;
            SaveCurrentPosition();

            // Tryb „powtarzaj jeden”: mpv zapętla natywnie, to ścieżka awaryjna.
            if (RepeatMode == RepeatMode.One)
            {
                var replayIndex = EffectiveCurrentIndex;
                if (replayIndex >= 0)
                {
                    await LoadPathCoreAsync(
                        Playlist[replayIndex].Path,
                        replayIndex,
                        startSeconds: 0,
                        autoPlay: true,
                        allowResume: false,
                        recordHistory: false,
                        updateNavigationHistory: false);
                }

                return;
            }

            int? nextIndex;
            if (IsShuffle)
            {
                nextIndex = TakeShuffleIndex(EffectiveCurrentIndex, refillWhenExhausted: RepeatMode == RepeatMode.All);
            }
            else
            {
                var candidate = PlaylistNavigator.GetAutoAdvanceIndex(
                    EffectiveCurrentIndex,
                    Playlist.Count,
                    RepeatMode,
                    shuffle: false,
                    _random);
                nextIndex = ResolvePlayableIndex(candidate, direction: 1, allowWrap: RepeatMode == RepeatMode.All);
            }

            if (nextIndex is null)
            {
                _playbackCompleted = true;
                _endedSeekPosition = null;
                SetStatus(PlaybackStatus.Ended, "Koniec playlisty");
                return;
            }

            await LoadPathCoreAsync(
                Playlist[nextIndex.Value].Path,
                nextIndex.Value,
                startSeconds: 0,
                autoPlay: true,
                allowResume: false,
                recordHistory: false,
                updateNavigationHistory: true);
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się przejść do następnego pliku.", ex);
            ShowToast(LocalizationService.Instance.T("Nie udało się odtworzyć następnego pliku."));
        }
        finally
        {
            _operationGate.Release();
            _navigating = false;
        }
    }

    private void OnEngineCrashed(object? sender, MpvCrashedEventArgs e)
    {
        if (!ReferenceEquals(sender, _engine)) return;
        _logger.Error("Awaria silnika mpv.", e.Exception);
        Ui(() => _ = HandleEngineCrashAsync(e));
    }

    private async Task HandleEngineCrashAsync(MpvCrashedEventArgs e)
    {
        if (_closing || _recovering)
        {
            return;
        }

        _recovering = true;
        try
        {
            ShowToast(LocalizationService.Instance.T("Silnik mpv uległ awarii — restartuję odtwarzanie…"));
            await Task.Delay(400);
            var path = _currentPath;
            var position = Position;
            var wasPlaying = IsPlaying;
            var hadMedia = HasMedia;

            await _operationGate.WaitAsync();
            try
            {
                await DisposeEngineAsync();
                var started = await StartEngineAsync(forceSoftware: true);
                if (!started)
                {
                    SetStatus(PlaybackStatus.Error, LocalizationService.Instance.T("Nie udało się przywrócić silnika mpv"));
                    return;
                }

                if (hadMedia && path is not null && File.Exists(path))
                {
                    await LoadPathCoreAsync(path, _currentIndex, position, wasPlaying, false, false);
                }
            }
            finally
            {
                _operationGate.Release();
            }
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się odzyskać odtwarzania po awarii mpv.", ex);
            SetStatus(PlaybackStatus.Error, LocalizationService.Instance.T("Awaria silnika mpv"));
            ShowToast(LocalizationService.Instance.T("Nie udało się przywrócić odtwarzania."));
        }
        finally
        {
            _recovering = false;
        }
    }

    private async Task DisposeEngineAsync()
    {
        var engine = _engine;
        _engine = null;
        if (engine is null) return;
        try
        {
            await engine.ShutdownAsync();
        }
        catch (Exception ex)
        {
            _logger.Warn($"Błąd podczas zatrzymywania mpv: {ex.Message}");
        }
        finally
        {
            try
            {
                await engine.DisposeAsync();
            }
            catch
            {
                // ignore
            }
        }
    }

    public async Task RestartEngineAsync(bool forceSoftware)
    {
        await _operationGate.WaitAsync();
        try
        {
            var path = _currentPath;
            var position = Position;
            var wasPlaying = IsPlaying;
            var hadMedia = HasMedia;
            SetBusy(true, LocalizationService.Instance.T("Restart silnika…"));
            await DisposeEngineAsync();
            var started = await StartEngineAsync(forceSoftware);
            if (started && hadMedia && path is not null && File.Exists(path))
            {
                await LoadPathCoreAsync(path, _currentIndex, position, wasPlaying, false, false);
            }

            SetEngineStatus(started ? "mpv: gotowy" : "Silnik mpv niedostępny");
        }
        finally
        {
            SetBusy(false);
            _operationGate.Release();
        }
    }

    public async Task OpenPathAsync(
        string path,
        double startSeconds = 0,
        bool autoPlay = true,
        bool allowResume = true,
        bool recordHistory = true,
        bool updateNavigationHistory = true)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        if (!File.Exists(path))
        {
            ShowToast(LocalizationService.Instance.F("Plik nie istnieje: {0}", Path.GetFileName(path)), osd: false);
            _logger.Warn($"Próba otwarcia nieistniejącego pliku: {path}");
            return;
        }

        if (!SupportedFormats.IsMediaFile(path))
        {
            ShowToast(LocalizationService.Instance.T("Nieobsługiwany format pliku."), osd: false);
            return;
        }

        await _operationGate.WaitAsync();
        try
        {
            if (_engine is not { IsRunning: true })
            {
                var started = await StartEngineAsync(forceSoftware: Settings.HardwareDecoding == HardwareDecodingMode.None);
                if (!started) return;
            }

            var index = EnsurePlaylistContains(path);
            await LoadPathCoreAsync(path, index, startSeconds, autoPlay, allowResume, recordHistory, updateNavigationHistory);
        }
        finally
        {
            _operationGate.Release();
        }
    }

    private async Task LoadPathCoreAsync(
        string path,
        int playlistIndex,
        double startSeconds,
        bool autoPlay,
        bool allowResume,
        bool recordHistory,
        bool updateNavigationHistory = true)
    {
        if (_engine is not { IsRunning: true })
        {
            throw new MpvException("Silnik mpv nie jest dostępny.");
        }

        _changingFile = true;
        _playbackCompleted = false;
        _endedSeekPosition = null;
        SetBusy(true, "Otwieranie…");
        SetStatus(PlaybackStatus.Opening);
        SaveCurrentPosition();

        if (_liveTranscriptionEnabled)
        {
            await StopLiveTranscriptionSessionAsync(restoreSelection: false);
        }

        // Przerwanie przygotowania napisów poprzedniego materiału, zanim zaczniemy
        // ładować nowy plik (jeden silnik whisper nie może obsłużyć dwóch zadań).
        await StopPreTranscriptionAsync();

        try
        {
            var resumePosition = Math.Max(0, startSeconds);
            if (resumePosition < 0.05 && allowResume && Settings.ResumePlayback)
            {
                var entry = await _services.History.GetAsync(path);
                if (entry is { CanResume: true })
                {
                    resumePosition = entry.Position;
                    _logger.Info($"Wznowienie od {resumePosition:0.0} s: {path}");
                }
            }

            Duration = 0;
            Position = 0;
            _autoSubtitlesPath = null;
            SubtitleOverlayText = string.Empty;

            // Gdy wstępna transkrypcja jest włączona, materiał ładujemy zatrzymany,
            // przygotowujemy napisy z całości, a dopiero potem zaczynamy odtwarzanie.
            var deferPlayback = autoPlay && Settings.PreTranscribeBeforePlayback;
            await _engine.LoadFileAsync(path, resumePosition, deferPlayback ? false : autoPlay);

            _currentPath = path;
            _lastStoppedPath = null;
            _lastPlayedPath = path;
            _currentIndex = playlistIndex >= 0 && playlistIndex < Playlist.Count ? playlistIndex : EnsurePlaylistContains(path);
            var item = _currentIndex >= 0 && _currentIndex < Playlist.Count ? Playlist[_currentIndex] : null;
            if (item is not null)
            {
                item.IsMissing = false;
                SelectedPlaylistItem = item;
                if (updateNavigationHistory)
                {
                    _playbackHistory.Record(item.Path);
                }

                _shuffleQueue.Remove(item.Path);
            }

            await ApplyLoopModeAsync();
            SyncShuffleQueue();

            if (_currentIndex >= 0 && _currentIndex < Playlist.Count)
            {
                _services.Settings.LastDirectory = Path.GetDirectoryName(path) ?? string.Empty;
            }

            var info = await _engine.GetMediaInfoAsync();
            MediaInfo = info;
            Duration = info.Duration;
            HasMedia = true;
            HasVideo = info.HasVideo;
            Title = string.IsNullOrWhiteSpace(info.Title) ? Path.GetFileName(path) : info.Title;
            if (item is not null && Duration > 0)
            {
                item.DurationSeconds = Duration;
            }

            UpdateMetadata();
            UpdateVideoInfoText();
            await RefreshAudioTracksAsync();
            await ApplyAudioMixAsync(save: false);
            await ApplyVideoPropertiesAsync();
            ResetAbLoop(refreshOnly: true);
            await ApplySubtitleSettingsAsync();
            await RefreshSubtitleOptionsAsync(keepSelection: false);
            await AutoLoadExternalSubtitlesAsync();
            await _engine.SetAudioDelayAsync(AudioDelaySeconds);
            _services.Settings.AudioDelaySeconds = AudioDelaySeconds;

            var preparedSubtitles = false;
            if (deferPlayback)
            {
                // Błąd lub anulowanie przygotowania napisów nie blokuje odtwarzania.
                preparedSubtitles = await TryPrepareSubtitlesBeforePlaybackAsync(path, showBusy: true);
            }

            // Gdy mamy gotowe napisy z całego materiału, nie uruchamiamy drugiej,
            // równoległej transkrypcji na żywo — odtwarzanie ma pozostać lekkie.
            await StartTranscriptionForCurrentMediaAsync(allowLive: !preparedSubtitles);

            if (deferPlayback && autoPlay)
            {
                try
                {
                    await _engine.PlayAsync();
                }
                catch (Exception ex)
                {
                    _logger.Warn($"Nie można wznowić odtwarzania po przygotowaniu napisów: {ex.Message}");
                }
            }

            SetStatus(
                autoPlay ? PlaybackStatus.Playing : PlaybackStatus.Paused,
                autoPlay ? "Odtwarzanie" : "Pauza",
                autoPlay);

            if (recordHistory)
            {
                await _services.History.RecordStartAsync(path, Title, Duration);
                _ = RefreshHistoryAsync();
            }

            SavePlaylistState();
            PersistActivePlaylistDocument();
            _logger.Info($"Odtwarzanie: {path} ({Duration:0.0} s, wideo: {HasVideo})");
        }
        catch (Exception ex)
        {
            _logger.Error($"Nie można otworzyć pliku: {path}", ex);
            HasMedia = false;
            HasVideo = false;
            MediaInfo = null;
            _currentPath = null;
            SetStatus(PlaybackStatus.Error, LocalizationService.Instance.F("Nie można otworzyć pliku: {0}", Path.GetFileName(path)));
            ShowToast(LocalizationService.Instance.F("Nie można otworzyć pliku: {0}", ex.Message));
            try
            {
                if (_engine is { IsRunning: true })
                {
                    await _engine.StopPlaybackAsync();
                }
            }
            catch
            {
                // ignore
            }

            throw;
        }
        finally
        {
            _changingFile = false;
            SetBusy(false);
        }
    }

    public async Task TogglePlayPauseAsync()
    {
        if (IsBusy) return;

        if (_engine is not { IsRunning: true })
        {
            var started = await StartEngineAsync(forceSoftware: Settings.HardwareDecoding == HardwareDecodingMode.None);
            if (!started) return;
        }

        if (!HasMedia)
        {
            var item = SelectedPlaylistItem ?? (_currentIndex >= 0 && _currentIndex < Playlist.Count ? Playlist[_currentIndex] : null)
                ?? Playlist.FirstOrDefault(i => !i.IsMissing)
                ?? (_lastStoppedPath is not null ? new PlaylistItem { Path = _lastStoppedPath } : null);

            if (item is not null)
            {
                await OpenPathAsync(item.Path);
                return;
            }

            await OpenFileDialogAsync();
            return;
        }

        // Po zakończeniu materiału (koniec playlisty albo wyłączone automatyczne
        // przejście do następnego pliku) mpv jest już bezczynny. „Odtwórz” ma wtedy
        // wczytać bieżący materiał od początku (albo od punktu wybranego przewijaniem)
        // — bez konieczności klikania „Zatrzymaj”.
        if ((_playbackCompleted || Status is PlaybackStatus.Ended or PlaybackStatus.Error)
            && !string.IsNullOrWhiteSpace(_currentPath))
        {
            var startSeconds = 0.0;
            if (_endedSeekPosition is { } seekPosition && seekPosition > 0)
            {
                startSeconds = Duration > 0
                    ? Math.Clamp(seekPosition, 0, Math.Max(0, Duration - 0.5))
                    : seekPosition;
            }

            _playbackCompleted = false;
            await OpenPathAsync(
                _currentPath,
                startSeconds: startSeconds,
                autoPlay: true,
                allowResume: false);
            return;
        }

        if (_engine is not { IsRunning: true }) return;
        try
        {
            await _engine.TogglePauseAsync();
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się przełączyć pauzy: {ex.Message}");
        }
    }

    public async Task StopAsync()
    {
        if (!HasMedia) return;
        SaveCurrentPosition();
        await StopTranscriptionForPlaybackStopAsync();
        var path = _currentPath;
        _autoAdvanceSuppressed = true;
        try
        {
            if (_engine is { IsRunning: true })
            {
                await _engine.StopPlaybackAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się zatrzymać odtwarzania: {ex.Message}");
        }
        finally
        {
            _autoAdvanceSuppressed = false;
        }

        _lastStoppedPath = path;
        _playbackCompleted = false;
        _endedSeekPosition = null;
        _currentPath = null;
        _currentIndex = -1;
        _playbackHistory.Reset();
        _shuffleQueue.Clear();
        HasMedia = false;
        HasVideo = false;
        MediaInfo = null;
        Duration = 0;
        Position = 0;
        SubtitleOverlayText = string.Empty;
        AudioTracks.Clear();
        SubtitleOptions.Clear();
        ExternalSubtitleCandidates.Clear();
        SetStatus(PlaybackStatus.Stopped, "Zatrzymano");
        SavePlaylistState();
        PersistActivePlaylistDocument();
        ShowToast("Odtwarzanie zatrzymane", osd: false);
    }

    public Task SeekToAsync(double seconds) => SeekToAsync(seconds, showOsd: true);

    public Task ScrubSeekAsync(double seconds, bool showOsd = false) => SeekToAsync(seconds, showOsd);

    private async Task SeekToAsync(double seconds, bool showOsd)
    {
        if (!HasMedia) return;
        var target = Math.Clamp(seconds, 0, Duration > 0 ? Duration : seconds);

        if (_playbackCompleted)
        {
            // Po końcu materiału mpv nie ma wczytanego pliku — przewinięcie tylko
            // zapamiętuje punkt, od którego „Odtwórz” rozpocznie odtwarzanie.
            Position = target;
            _lastPositionUi = DateTime.UtcNow;
            _endedSeekPosition = target;
            return;
        }

        Position = target;
        _lastPositionUi = DateTime.UtcNow;
        if (_engine is not { IsRunning: true }) return;
        try
        {
            await _engine.SeekAsync(target);
            if (showOsd)
            {
                await _engine.ShowTextAsync(TimeFormatter.FormatDuration(target), 700);
            }

            _transcription?.NotifySeek(target);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się przewinąć: {ex.Message}");
        }
    }

    public async Task SeekRelativeAsync(double delta)
    {
        if (!HasMedia) return;
        var target = Math.Clamp(Position + delta, 0, Duration > 0 ? Duration : Position + delta);
        await SeekToAsync(target);
    }

    public void BeginSeek()
    {
        if (!HasMedia) return;
        _isSeeking = true;
    }

    public async Task EndSeekAsync()
    {
        if (!_isSeeking) return;
        _isSeeking = false;
        await SeekToAsync(Position);
    }

    public async Task NextAsync()
    {
        if (Playlist.Count == 0)
        {
            ShowToast(LocalizationService.Instance.T("Playlista jest pusta"), osd: false);
            return;
        }

        if (_navigating) return;

        _navigating = true;
        try
        {
            var currentIndex = EffectiveCurrentIndex;

            if (IsShuffle)
            {
                // Jeżeli użytkownik cofnął się historią, „następny” wraca tą samą drogą.
                if (await TryPlayHistoryForwardAsync()) return;

                var shuffleIndex = TakeShuffleIndex(
                    currentIndex,
                    refillWhenExhausted: RepeatMode == RepeatMode.All);
                if (shuffleIndex is null)
                {
                    ShowToast("Koniec playlisty", osd: false);
                    return;
                }

                await PlayIndexAsync(shuffleIndex.Value);
                return;
            }

            var candidate = PlaylistNavigator.GetNextIndex(
                currentIndex >= 0 ? currentIndex : 0,
                Playlist.Count,
                RepeatMode,
                shuffle: false,
                _random);
            var resolved = ResolvePlayableIndex(
                candidate,
                direction: 1,
                allowWrap: RepeatMode == RepeatMode.All);

            if (resolved is null)
            {
                ShowToast(LocalizationService.Instance.T("To ostatni materiał na playliście"), osd: false);
                return;
            }

            await PlayIndexAsync(resolved.Value);
        }
        finally
        {
            _navigating = false;
        }
    }

    public async Task PreviousAsync()
    {
        if (Playlist.Count == 0)
        {
            ShowToast(LocalizationService.Instance.T("Playlista jest pusta"), osd: false);
            return;
        }

        if (_navigating) return;

        _navigating = true;
        try
        {
            if (IsShuffle)
            {
                // W trybie losowym „poprzedni” wraca do faktycznie odtwarzanej pozycji.
                if (await TryPlayHistoryBackAsync()) return;

                if (await TryRestartCurrentAsync()) return;

                var shuffleIndex = TakeShuffleIndex(
                    EffectiveCurrentIndex,
                    refillWhenExhausted: RepeatMode == RepeatMode.All);
                if (shuffleIndex is null)
                {
                    ShowToast(LocalizationService.Instance.T("Brak wcześniejszych materiałów"), osd: false);
                    return;
                }

                await PlayIndexAsync(shuffleIndex.Value);
                return;
            }

            if (await TryRestartCurrentAsync()) return;

            var candidate = PlaylistNavigator.GetPreviousIndex(
                EffectiveCurrentIndex >= 0 ? EffectiveCurrentIndex : Playlist.Count - 1,
                Playlist.Count,
                RepeatMode,
                shuffle: false,
                _random);
            var resolved = ResolvePlayableIndex(
                candidate,
                direction: -1,
                allowWrap: RepeatMode == RepeatMode.All);

            if (resolved is null)
            {
                ShowToast(LocalizationService.Instance.T("To pierwszy materiał na playliście"), osd: false);
                return;
            }

            await PlayIndexAsync(resolved.Value);
        }
        finally
        {
            _navigating = false;
        }
    }

    /// <summary>
    /// Wznawia bieżący materiał od początku. Zwraca <c>false</c>, jeśli nie ma
    /// czego wznawiać albo silnik odrzucił przewijanie (np. po zakończeniu pliku) —
    /// wtedy „poprzedni” powinien przejść do wcześniejszej pozycji playlisty.
    /// </summary>
    private async Task<bool> TryRestartCurrentAsync()
    {
        if (!HasMedia || Position <= 5 || _engine is not { IsRunning: true }) return false;
        if (Status is not (PlaybackStatus.Playing or PlaybackStatus.Paused)) return false;

        try
        {
            Position = 0;
            _lastPositionUi = DateTime.UtcNow;
            await _engine.SeekAsync(0);
            await _engine.ShowTextAsync(TimeFormatter.FormatDuration(0), 700);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się wrócić do początku materiału: {ex.Message}");
            return false;
        }
    }

    private async Task<bool> PlayIndexAsync(
        int index,
        double start = 0,
        bool updateNavigationHistory = true,
        bool allowResume = true,
        bool autoPlay = true)
    {
        if (index < 0 || index >= Playlist.Count) return false;
        var item = Playlist[index];
        if (item.IsMissing || !File.Exists(item.Path))
        {
            item.IsMissing = true;
            _playbackHistory.Remove(item.Path);
            _shuffleQueue.Remove(item.Path);
            ShowToast($"Brak pliku: {item.FileName}", osd: false);
            return false;
        }

        await OpenPathAsync(
            item.Path,
            start,
            autoPlay,
            allowResume,
            updateNavigationHistory: updateNavigationHistory);
        return true;
    }

    public async Task SetSpeedAsync(double speed)
    {
        var clamped = TimeFormatter.ClampSpeed(speed);
        Speed = clamped;
        ShowToast(LocalizationService.Instance.F("Prędkość: {0}", TimeFormatter.FormatSpeed(clamped)));
        await Task.CompletedTask;
    }

    public void VolumeUp() => Volume = Math.Min(130, Volume + 5);
    public void VolumeDown() => Volume = Math.Max(0, Volume - 5);
    public void ToggleMute()
    {
        Muted = !Muted;
        ShowToast(Muted
            ? LocalizationService.Instance.T("Wyciszono")
            : LocalizationService.Instance.T("Dźwięk włączony"));
    }

    public async Task FrameStepAsync(bool forward)
    {
        if (!HasMedia || _engine is not { IsRunning: true }) return;
        try
        {
            await _engine.PauseAsync();
            await _engine.FrameStepAsync(forward);
            await Task.Delay(160);
            var pos = await _engine.GetTimePosAsync();
            if (pos is not null)
            {
                _position = pos.Value;
                OnPropertyChanged(nameof(Position));
                OnPropertyChanged(nameof(PositionText));
            }
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się przejść o klatkę: {ex.Message}");
        }
    }

    public async Task TakeScreenshotAsync()
    {
        if (!HasMedia || _engine is not { IsRunning: true })
        {
            ShowToast(LocalizationService.Instance.T("Brak odtwarzanego materiału"), osd: false);
            return;
        }

        try
        {
            var directory = string.IsNullOrWhiteSpace(Settings.ScreenshotDirectory)
                ? _services.Paths.DefaultScreenshotDirectory
                : Settings.ScreenshotDirectory;
            Directory.CreateDirectory(directory);

            var baseName = Path.GetFileNameWithoutExtension(_currentPath ?? "lumen");
            foreach (var invalid in Path.GetInvalidFileNameChars())
            {
                baseName = baseName.Replace(invalid, '_');
            }

            var fileName = $"{baseName}_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.png";
            var path = Path.Combine(directory, fileName);
            var counter = 2;
            while (File.Exists(path))
            {
                path = Path.Combine(directory, $"{baseName}_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}_{counter++}.png");
            }

            await _engine.ScreenshotAsync(path, Settings.ScreenshotWithSubtitles && SubtitlesVisible);
            _services.Screenshots.Add(new ScreenshotEntry
            {
                FilePath = path,
                MediaPath = _currentPath ?? string.Empty,
                MediaTitle = Title,
                PositionSeconds = Position,
                CreatedUtc = DateTime.UtcNow
            });
            RefreshScreenshots();
            ShowToast(LocalizationService.Instance.F("Zapisano zrzut: {0}", Path.GetFileName(path)));
        }
        catch (Exception ex)
        {
            _logger.Error("Nie udało się zapisać zrzutu ekranu.", ex);
            ShowToast(LocalizationService.Instance.F("Błąd zrzutu ekranu: {0}", ex.Message));
        }
    }

    public async Task SetAbPointAAsync()
    {
        if (!HasMedia) return;
        _abStart = Position;
        if (_abEnd is not null && _abEnd <= _abStart)
        {
            _abEnd = null;
        }

        await ApplyAbLoopAsync();
        ShowToast(LocalizationService.Instance.F("Pętla A: {0}", TimeFormatter.FormatDuration(_abStart.Value)));
    }

    public async Task SetAbPointBAsync()
    {
        if (!HasMedia) return;
        if (_abStart is not null && Position <= _abStart.Value)
        {
            ShowToast(LocalizationService.Instance.T("Punkt B musi znajdować się po punkcie A."), osd: false);
            return;
        }

        _abEnd = Position;
        await ApplyAbLoopAsync();
        ShowToast(LocalizationService.Instance.F("Pętla B: {0}", TimeFormatter.FormatDuration(_abEnd.Value)));
    }

    public async Task ClearAbLoopAsync()
    {
        _abStart = null;
        _abEnd = null;
        await ApplyAbLoopAsync();
        ShowToast(LocalizationService.Instance.T("Pętla A-B wyczyszczona"));
    }

    private async Task ApplyAbLoopAsync()
    {
        RaiseAbLoopProperties();
        try
        {
            if (_engine is { IsRunning: true })
            {
                await _engine.SetAbLoopAsync(_abStart, _abEnd);
            }
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się ustawić pętli A-B: {ex.Message}");
        }
    }

    private void ResetAbLoop(bool refreshOnly = false)
    {
        _abStart = null;
        _abEnd = null;
        RaiseAbLoopProperties();
        if (!refreshOnly && _engine is { IsRunning: true })
        {
            Observe(_engine.SetAbLoopAsync(null, null));
        }
    }

    public async Task ApplySettingsAsync(SettingsViewModel model)
    {
        if (!model.Validate(out var error))
        {
            ShowToast(error ?? LocalizationService.Instance.T("Nieprawidłowe ustawienia"), osd: false);
            return;
        }

        var previousHardware = Settings.HardwareDecoding;
        model.ApplyTo(Settings);
        var language = LocalizationService.Parse(Settings.UiLanguage);
        if (LocalizationService.Instance.SelectedLanguage != language)
        {
            LocalizationService.Instance.SetLanguage(language);
            RefreshLocalization();
        }

        _services.SaveSettings();
        ThemeService.Apply(Settings);
        ReloadShortcuts();

        _isSidePanelOpen = Settings.ShowSidePanel;
        OnPropertyChanged(nameof(IsSidePanelOpen));
        _alwaysOnTop = Settings.AlwaysOnTop;
        OnPropertyChanged(nameof(AlwaysOnTop));
        _subtitleFontSize = Settings.SubtitleFontSize;
        _subtitlePosition = Settings.SubtitlePosition;
        _subtitleDelaySeconds = Settings.SubtitleDelayMs / 1000.0;
        _subtitleColor = NormalizeColor(Settings.SubtitleColor) ?? "#FFFFFFFF";
        _subtitlesVisible = Settings.SubtitlesVisible;
        ShowAbMarkers = Settings.ShowAbMarkers;
        HighlightAbLoopRegion = Settings.HighlightAbLoopRegion;
        OnPropertyChanged(nameof(SubtitleFontSize));
        OnPropertyChanged(nameof(SubtitleFontSizeText));
        OnPropertyChanged(nameof(SubtitlePosition));
        OnPropertyChanged(nameof(SubtitlePositionText));
        OnPropertyChanged(nameof(SubtitleDelaySeconds));
        OnPropertyChanged(nameof(SubtitleDelayText));
        OnPropertyChanged(nameof(SubtitleColor));
        OnPropertyChanged(nameof(SubtitlesVisible));
        await ApplySubtitleSettingsAsync();

        if (Settings.HardwareDecoding != previousHardware && HasMedia)
        {
            await RestartEngineAsync(Settings.HardwareDecoding == HardwareDecodingMode.None);
        }

        RefreshTranscriptionModels(Settings.TranscriptionModel);
        _selectedTranscriptionLanguage = TranscriptionLanguageCatalog.Find(Settings.TranscriptionLanguage);
        OnPropertyChanged(nameof(SelectedTranscriptionLanguage));

        if (_liveTranscriptionEnabled != Settings.LiveTranscriptionEnabled)
        {
            LiveTranscriptionEnabled = Settings.LiveTranscriptionEnabled;
        }
        else if (_liveTranscriptionEnabled && _transcription?.IsRunning == true)
        {
            await StartLiveTranscriptionAsync();
        }

        ShowToast(LocalizationService.Instance.T("Ustawienia zapisane"));
    }

    public void AdjustAudioDelay(double delta)
    {
        AudioDelaySeconds = Math.Clamp(AudioDelaySeconds + delta, -10, 10);
        ShowToast(LocalizationService.Instance.F("Opóźnienie dźwięku: {0}", AudioDelayText));
    }

    public void AdjustSubtitleDelay(double delta)
    {
        SubtitleDelaySeconds = Math.Clamp(SubtitleDelaySeconds + delta, -30, 30);
        ShowToast(LocalizationService.Instance.F("Opóźnienie napisów: {0}", SubtitleDelayText));
    }
}
