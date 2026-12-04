using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;

namespace LumenPlayer.Engine.Mpv;

public sealed class MpvEngine : IAsyncDisposable
{
    private readonly MpvEngineOptions _options;
    private readonly IAppLogger _logger;
    private readonly SemaphoreSlim _startGate = new(1, 1);
    private readonly SemaphoreSlim _loadGate = new(1, 1);
    private readonly object _stateSync = new();
    private readonly Dictionary<string, JsonElement?> _latest = new(StringComparer.Ordinal);
    private MpvProcess? _process;
    private MpvIpcClient? _client;
    private TaskCompletionSource<MpvFileLoadedEventArgs>? _pendingLoad;
    private IReadOnlyList<MediaTrackInfo> _tracks = [];
    private string? _currentPath;
    private bool _stopping;
    private bool _disposed;
    private int _crashRaised;
    private long _nextObserveId = 1;

    private static readonly string[] ObservedProperties =
    [
        MpvProperties.TimePos, MpvProperties.PlaybackTime, MpvProperties.Duration, MpvProperties.Pause,
        MpvProperties.Volume, MpvProperties.Mute, MpvProperties.Speed, MpvProperties.TrackList,
        MpvProperties.Sid, MpvProperties.Aid, MpvProperties.MediaTitle, MpvProperties.Path,
        MpvProperties.Width, MpvProperties.Height, MpvProperties.VideoCodec, MpvProperties.AudioCodec,
        MpvProperties.ContainerFps, MpvProperties.EstimatedFrameNumber, MpvProperties.EstimatedFrameCount,
        MpvProperties.HwdecCurrent, MpvProperties.DemuxerCacheTime, MpvProperties.PausedForCache,
        MpvProperties.EofReached, MpvProperties.IdleActive, MpvProperties.FileSize, MpvProperties.FileFormat,
        MpvProperties.VideoBitrate, MpvProperties.AudioBitrate, MpvProperties.Metadata,
        MpvProperties.ChapterList, MpvProperties.AbLoopA, MpvProperties.AbLoopB, MpvProperties.VideoZoom,
        MpvProperties.VideoPanX, MpvProperties.VideoPanY, MpvProperties.SubDelay, MpvProperties.AudioDelay,
        MpvProperties.SubVisibility, MpvProperties.SubText,
        MpvProperties.SubFontSize, MpvProperties.SubColor, MpvProperties.SubPosition,
        MpvProperties.Brightness, MpvProperties.Contrast, MpvProperties.Saturation, MpvProperties.Gamma,
        MpvProperties.Sharpness, MpvProperties.AudioPitchCorrection, MpvProperties.VideoAspectOverride,
        MpvProperties.Deinterlace, MpvProperties.LavfiComplex
    ];

    public MpvEngine(MpvEngineOptions options, IAppLogger logger)
    {
        _options = options;
        _logger = logger;
    }

    public event EventHandler? Ready;
    public event EventHandler<MpvPropertyEventArgs>? PropertyChanged;
    public event EventHandler<IReadOnlyList<MediaTrackInfo>>? TracksChanged;
    public event EventHandler<MediaInfo>? MediaInfoChanged;
    public event EventHandler<MpvFileLoadedEventArgs>? FileLoaded;
    public event EventHandler<MpvEndFileEventArgs>? EndFile;
    public event EventHandler<string>? LogMessage;
    public event EventHandler<MpvCrashedEventArgs>? Crashed;

    public bool IsRunning => !_disposed && _client?.IsConnected == true && _process is { HasExited: false };
    public string? CurrentPath => _currentPath;
    public IReadOnlyList<MediaTrackInfo> CurrentTracks => _tracks;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _startGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (IsRunning)
            {
                return;
            }

            await StopInternalAsync(cancellationToken).ConfigureAwait(false);
            _stopping = false;
            _crashRaised = 0;
            _tracks = [];
            _currentPath = null;
            lock (_stateSync) { _latest.Clear(); }

            var pipeName = $"lumen-{Environment.ProcessId}-{Guid.NewGuid():N}";
            var pipePath = @"\\.\pipe\" + pipeName;

            _process = MpvProcess.Start(new MpvProcessOptions
            {
                MpvPath = _options.MpvPath,
                LogDirectory = _options.LogDirectory,
                VideoWindowHandle = _options.Headless ? null : _options.VideoWindowHandle,
                Headless = _options.Headless,
                HardwareDecoding = _options.HardwareDecoding,
                Volume = _options.Volume,
                Muted = _options.Muted,
                Speed = _options.Speed,
                PitchCorrection = _options.PitchCorrection,
                ScreenshotDirectory = _options.ScreenshotDirectory,
                CacheSeconds = _options.CacheSeconds
            }, pipePath, _logger);

            _process.Exited += OnProcessExited;
            _client = new MpvIpcClient(pipeName, _logger);
            _client.EventReceived += OnIpcEvent;
            _client.Disconnected += OnIpcDisconnected;

            try
            {
                await _client.ConnectAsync(TimeSpan.FromSeconds(25), () => _process is { HasExited: false }, cancellationToken)
                    .ConfigureAwait(false);
                await _client.RequestLogMessagesAsync("warn").ConfigureAwait(false);

                foreach (var property in ObservedProperties)
                {
                    try
                    {
                        await _client.ObservePropertyAsync(_nextObserveId++, property).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        _logger.Warn($"Nie można obserwować właściwości mpv '{property}': {ex.Message}");
                    }
                }

                _logger.Info($"Silnik mpv uruchomiony (PID {_process.ProcessId}, log: {_process.LogFile}).");
                Ready?.Invoke(this, EventArgs.Empty);
            }
            catch
            {
                await StopInternalAsync(CancellationToken.None).ConfigureAwait(false);
                throw;
            }
        }
        finally
        {
            _startGate.Release();
        }
    }

    public async Task ShutdownAsync()
    {
        await _startGate.WaitAsync().ConfigureAwait(false);
        try
        {
            await StopInternalAsync(CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            _startGate.Release();
        }
    }

    private async Task StopInternalAsync(CancellationToken cancellationToken)
    {
        _stopping = true;
        var client = _client;
        var process = _process;
        _client = null;
        _process = null;

        CompletePendingLoad(new OperationCanceledException("Odtwarzanie zostało zatrzymane."));

        if (client is not null)
        {
            try
            {
                if (client.IsConnected)
                {
                    await client.CommandAsync(TimeSpan.FromSeconds(2), cancellationToken, "quit").ConfigureAwait(false);
                }
            }
            catch
            {
                // mpv mógł już zakończyć działanie.
            }
        }

        if (process is not null)
        {
            if (!await process.WaitForExitAsync(TimeSpan.FromSeconds(3), cancellationToken).ConfigureAwait(false))
            {
                process.Kill();
                await process.WaitForExitAsync(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false);
            }
        }

        if (client is not null)
        {
            await client.DisposeAsync().ConfigureAwait(false);
        }

        process?.Dispose();
        _tracks = [];
        _currentPath = null;
        lock (_stateSync) { _latest.Clear(); }
    }

    private void OnProcessExited(object? sender, EventArgs e)
    {
        if (_stopping || _disposed) return;
        var exitCode = _process?.ExitCode;
        var tail = _process?.StderrTail ?? string.Empty;
        var message = exitCode is null
            ? "Proces mpv zakończył działanie."
            : $"Proces mpv zakończył działanie (kod {exitCode}).";
        if (!string.IsNullOrWhiteSpace(tail))
        {
            message += Environment.NewLine + tail;
        }

        CompletePendingLoad(new MpvProcessExitedException(message, exitCode));
        RaiseCrash(new MpvCrashedEventArgs(message, exitCode));
    }

    private void OnIpcDisconnected(object? sender, Exception? exception)
    {
        if (_stopping || _disposed) return;
        if (_process is { HasExited: true } process)
        {
            var message = $"Proces mpv zakończył działanie (kod {process.ExitCode}).";
            CompletePendingLoad(new MpvProcessExitedException(message, process.ExitCode));
            RaiseCrash(new MpvCrashedEventArgs(message, process.ExitCode, exception));
            return;
        }

        var text = exception is null
            ? "Połączenie IPC z mpv zostało przerwane."
            : $"Połączenie IPC z mpv zostało przerwane: {exception.Message}";
        CompletePendingLoad(new MpvException(text, exception ?? new InvalidOperationException(text)));
        RaiseCrash(new MpvCrashedEventArgs(text, null, exception));
    }

    private void RaiseCrash(MpvCrashedEventArgs args)
    {
        if (Interlocked.Exchange(ref _crashRaised, 1) != 0) return;
        _logger.Error(args.Message, args.Exception);
        try
        {
            Crashed?.Invoke(this, args);
        }
        catch (Exception ex)
        {
            _logger.Error("Wyjątek w obsłudze awarii mpv.", ex);
        }
    }

    private void OnIpcEvent(object? sender, MpvIpcEvent e)
    {
        try
        {
            switch (e.Name)
            {
                case "property-change":
                    HandlePropertyChange(e.PropertyName, e.Data);
                    break;
                case "file-loaded":
                    HandleFileLoaded();
                    break;
                case "end-file":
                    HandleEndFile(e.Data);
                    break;
                case "log-message":
                    HandleLogMessage(e.Data);
                    break;
                case "shutdown":
                    if (!_stopping) RaiseCrash(new MpvCrashedEventArgs("mpv zgłosił zamknięcie."));
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"Błąd obsługi zdarzenia mpv '{e.Name}'.", ex);
        }
    }

    private void HandlePropertyChange(string? name, JsonElement? data)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        lock (_stateSync)
        {
            _latest[name] = data?.Clone();
        }

        if (name == MpvProperties.TrackList)
        {
            _tracks = MpvTrackParser.Parse(data);
            RaiseTracksChanged();
        }

        try
        {
            PropertyChanged?.Invoke(this, new MpvPropertyEventArgs(name, data));
        }
        catch (Exception ex)
        {
            _logger.Error($"Wyjątek w obsłudze właściwości '{name}'.", ex);
        }
    }

    private void HandleFileLoaded()
    {
        _logger.Info($"mpv załadował plik: {_currentPath}");
        if (_tracks.Count == 0)
        {
            _ = RefreshTracksSafeAsync();
        }

        var args = new MpvFileLoadedEventArgs
        {
            Path = _currentPath,
            Tracks = _tracks
        };
        CompletePendingLoad(null, args);
        try
        {
            FileLoaded?.Invoke(this, args);
        }
        catch (Exception ex)
        {
            _logger.Error("Wyjątek w obsłudze zdarzenia file-loaded.", ex);
        }

        _ = RefreshMediaInfoSafeAsync();
    }

    private void HandleEndFile(JsonElement? data)
    {
        string? reason = null;
        string? error = null;
        if (data is { ValueKind: JsonValueKind.Object } element)
        {
            if (element.TryGetProperty("reason", out var reasonElement))
            {
                reason = reasonElement.GetString();
            }

            if (element.TryGetProperty("error", out var errorElement))
            {
                error = errorElement.GetString();
            }
        }

        if (string.Equals(reason, "error", StringComparison.OrdinalIgnoreCase))
        {
            _logger.Warn($"mpv zakończył plik z błędem: {error ?? "nieznany błąd"}");
            CompletePendingLoad(new MpvException($"Nie można odtworzyć pliku: {error ?? "nieznany błąd"}"));
        }

        var args = new MpvEndFileEventArgs
        {
            Reason = reason,
            Error = error,
            Path = _currentPath
        };
        try
        {
            EndFile?.Invoke(this, args);
        }
        catch (Exception ex)
        {
            _logger.Error("Wyjątek w obsłudze zdarzenia end-file.", ex);
        }
    }

    private void HandleLogMessage(JsonElement? data)
    {
        if (data is not { ValueKind: JsonValueKind.Object } element) return;
        var level = element.TryGetProperty("level", out var levelElement) ? levelElement.GetString() ?? "info" : "info";
        var text = element.TryGetProperty("text", out var textElement) ? textElement.GetString() ?? string.Empty : string.Empty;
        if (string.IsNullOrWhiteSpace(text)) return;
        _logger.Mpv(level, text);
        try
        {
            LogMessage?.Invoke(this, $"[{level}] {text}");
        }
        catch
        {
            // ignore
        }
    }

    private void CompletePendingLoad(Exception? error, MpvFileLoadedEventArgs? args = null)
    {
        TaskCompletionSource<MpvFileLoadedEventArgs>? pending;
        lock (_stateSync)
        {
            pending = _pendingLoad;
            _pendingLoad = null;
        }

        if (pending is null) return;
        if (error is not null) pending.TrySetException(error);
        else pending.TrySetResult(args ?? new MpvFileLoadedEventArgs { Path = _currentPath, Tracks = _tracks });
    }

    private void RaiseTracksChanged()
    {
        try
        {
            TracksChanged?.Invoke(this, _tracks);
        }
        catch (Exception ex)
        {
            _logger.Error("Wyjątek w obsłudze zmiany listy ścieżek.", ex);
        }
    }

    private async Task RefreshTracksSafeAsync()
    {
        try
        {
            await GetTracksAsync().ConfigureAwait(false);
            RaiseTracksChanged();
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się odświeżyć listy ścieżek: {ex.Message}");
        }
    }

    private async Task RefreshMediaInfoSafeAsync()
    {
        try
        {
            var info = await GetMediaInfoAsync().ConfigureAwait(false);
            MediaInfoChanged?.Invoke(this, info);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się odczytać informacji o pliku: {ex.Message}");
        }
    }

    public async Task<MpvFileLoadedEventArgs> LoadFileAsync(
        string path,
        double startSeconds = 0,
        bool autoPlay = true,
        CancellationToken cancellationToken = default)
    {
        EnsureStarted();
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Plik nie istnieje.", path);
        }

        await _loadGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        var previousPath = _currentPath;
        try
        {
            var tcs = new TaskCompletionSource<MpvFileLoadedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_stateSync)
            {
                _pendingLoad?.TrySetCanceled(cancellationToken);
                _pendingLoad = tcs;
            }

            _currentPath = path;
            var options = new List<string>
            {
                "pause=" + (autoPlay ? "no" : "yes")
            };
            if (startSeconds > 0.05)
            {
                options.Insert(0, "start=" + startSeconds.ToString("0.###", CultureInfo.InvariantCulture));
            }

            _logger.Info($"Otwieranie pliku: {path} (start: {startSeconds:0.###} s, autoPlay: {autoPlay})");
            await _client!.CommandAsync("loadfile", path, "replace", -1, string.Join(",", options))
                .ConfigureAwait(false);

            var loaded = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
            _logger.Info($"Plik załadowany: {path}");
            return loaded;
        }
        catch (TimeoutException)
        {
            lock (_stateSync) { _pendingLoad = null; }
            _currentPath = previousPath;
            try { await _client!.CommandAsync("stop").ConfigureAwait(false); } catch { /* ignore */ }
            throw new MpvException("Przekroczono czas oczekiwania na załadowanie pliku przez mpv.");
        }
        catch
        {
            _currentPath = previousPath;
            throw;
        }
        finally
        {
            _loadGate.Release();
        }
    }

    public async Task StopPlaybackAsync()
    {
        EnsureStarted();
        await _loadGate.WaitAsync().ConfigureAwait(false);
        try
        {
            CompletePendingLoad(new OperationCanceledException("Odtwarzanie zatrzymane."));
            _currentPath = null;
            await _client!.CommandAsync("stop").ConfigureAwait(false);
        }
        finally
        {
            _loadGate.Release();
        }
    }

    public Task PlayAsync() => SetPropertyAsync(MpvProperties.Pause, false);
    public Task PauseAsync() => SetPropertyAsync(MpvProperties.Pause, true);

    public async Task TogglePauseAsync()
    {
        EnsureStarted();
        await _client!.CommandAsync("cycle", MpvProperties.Pause).ConfigureAwait(false);
    }

    public Task SetSpeedAsync(double speed) => SetPropertyAsync(MpvProperties.Speed, Math.Clamp(Math.Round(speed, 2), 0.25, 4.0));
    public Task SetVolumeAsync(double volume) => SetPropertyAsync(MpvProperties.Volume, Math.Clamp(Math.Round(volume), 0, 130));
    public Task SetMuteAsync(bool muted) => SetPropertyAsync(MpvProperties.Mute, muted);
    public Task SetPitchCorrectionAsync(bool enabled) => SetPropertyAsync(MpvProperties.AudioPitchCorrection, enabled);

    /// <summary>Natywne zapętlenie bieżącego pliku (tryb „powtarzaj jeden”).</summary>
    public Task SetLoopFileAsync(bool enabled) =>
        SetPropertyAsync("loop-file", enabled ? "inf" : "no");
    public Task SetAudioDelayAsync(double seconds) => SetPropertyAsync(MpvProperties.AudioDelay, Math.Clamp(seconds, -10, 10));

    public async Task SetSubtitleTrackAsync(int? trackId)
    {
        EnsureStarted();
        await _client!.SetPropertyAsync(MpvProperties.Sid, trackId is > 0 ? trackId.Value : "no").ConfigureAwait(false);
    }

    public async Task SetAudioTrackAsync(int? trackId)
    {
        EnsureStarted();
        await _client!.SetPropertyAsync(MpvProperties.Aid, trackId is > 0 ? trackId.Value : "no").ConfigureAwait(false);
    }

    public Task SetSubtitleVisibilityAsync(bool visible) => SetPropertyAsync(MpvProperties.SubVisibility, visible);
    public Task SetSubtitleDelayAsync(double seconds) => SetPropertyAsync(MpvProperties.SubDelay, seconds);
    public Task SetSubtitleFontSizeAsync(double size) => SetPropertyAsync(MpvProperties.SubFontSize, Math.Clamp(size, 8, 160));
    public Task SetSubtitleColorAsync(string color) => SetPropertyAsync(MpvProperties.SubColor, color);
    public Task SetSubtitlePositionAsync(double position) => SetPropertyAsync(MpvProperties.SubPosition, Math.Clamp(position, 0, 100));

    public async Task<int?> AddSubtitleAsync(string path, bool select = true, string? title = null, string? language = null)
    {
        EnsureStarted();
        if (!File.Exists(path)) throw new FileNotFoundException("Plik napisów nie istnieje.", path);
        var args = new List<object> { "sub-add", path, select ? "select" : "auto" };
        if (title is not null || language is not null)
        {
            args.Add(title ?? string.Empty);
        }
        if (language is not null)
        {
            args.Add(language);
        }

        var result = await _client!.CommandAsync(args.ToArray()).ConfigureAwait(false);
        _logger.Info($"Dodano napisy: {path}");
        return MpvJson.ToInt(result);
    }

    /// <summary>Odświeża zawartość plików napisów dodanych przez sub-add bez zmiany wyboru ścieżki.</summary>
    public async Task ReloadSubtitlesAsync()
    {
        EnsureStarted();
        try
        {
            await _client!.CommandAsync("sub-reload").ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się odświeżyć napisów: {ex.Message}");
        }
    }

    public async Task SetAudioGraphAsync(string? graph)
    {
        EnsureStarted();
        await _client!.SetPropertyAsync(MpvProperties.LavfiComplex, graph ?? string.Empty).ConfigureAwait(false);
    }

    public async Task SetAudioFilterAsync(string? filter)
    {
        EnsureStarted();
        await _client!.SetPropertyAsync(MpvProperties.AudioFilter, filter ?? string.Empty).ConfigureAwait(false);
    }

    public async Task SeekAsync(double seconds, bool exact = true)
    {
        EnsureStarted();
        seconds = Math.Max(0, seconds);
        await _client!.CommandAsync("seek", seconds, exact ? "absolute+exact" : "absolute").ConfigureAwait(false);
    }

    public async Task SeekRelativeAsync(double delta, bool exact = true)
    {
        EnsureStarted();
        await _client!.CommandAsync("seek", delta, exact ? "relative+exact" : "relative").ConfigureAwait(false);
    }

    public async Task FrameStepAsync(bool forward)
    {
        EnsureStarted();
        await _client!.CommandAsync(forward ? "frame-step" : "frame-back-step").ConfigureAwait(false);
    }

    public async Task SetAbLoopAsync(double? a, double? b)
    {
        EnsureStarted();
        if (a is null)
        {
            await _client!.SetPropertyAsync(MpvProperties.AbLoopA, "no").ConfigureAwait(false);
        }
        else
        {
            await _client!.SetPropertyAsync(MpvProperties.AbLoopA, a.Value).ConfigureAwait(false);
        }

        if (b is null)
        {
            await _client!.SetPropertyAsync(MpvProperties.AbLoopB, "no").ConfigureAwait(false);
        }
        else
        {
            await _client!.SetPropertyAsync(MpvProperties.AbLoopB, b.Value).ConfigureAwait(false);
        }
    }

    public async Task<string> ScreenshotAsync(string path, bool includeSubtitles)
    {
        EnsureStarted();
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
        await _client!.CommandAsync("screenshot-to-file", path, includeSubtitles ? "subtitles" : "video")
            .ConfigureAwait(false);
        _logger.Info($"Zapisano zrzut ekranu: {path}");
        return path;
    }

    public async Task ShowTextAsync(string text, int durationMs = 1500)
    {
        if (!IsRunning) return;
        await _client!.CommandAsync("show-text", text, durationMs).ConfigureAwait(false);
    }

    public async Task SetPropertyAsync(string name, object value)
    {
        EnsureStarted();
        await _client!.SetPropertyAsync(name, value).ConfigureAwait(false);
    }

    public async Task<JsonElement?> GetPropertyAsync(string name)
    {
        EnsureStarted();
        return await _client!.GetPropertyAsync(name).ConfigureAwait(false);
    }

    public async Task SetHardwareDecodingAsync(string mode)
    {
        await SetPropertyAsync("hwdec", mode).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<MediaTrackInfo>> GetTracksAsync()
    {
        EnsureStarted();
        var data = await _client!.GetPropertyAsync(MpvProperties.TrackList).ConfigureAwait(false);
        _tracks = MpvTrackParser.Parse(data);
        return _tracks;
    }

    public async Task<MediaInfo> GetMediaInfoAsync()
    {
        EnsureStarted();
        var path = _currentPath ?? string.Empty;
        var tracks = await GetTracksAsync().ConfigureAwait(false);
        var duration = MpvJson.ToDouble(await _client!.GetPropertyAsync(MpvProperties.Duration).ConfigureAwait(false)) ?? 0;
        var width = MpvJson.ToInt(await _client!.GetPropertyAsync(MpvProperties.Width).ConfigureAwait(false));
        var height = MpvJson.ToInt(await _client!.GetPropertyAsync(MpvProperties.Height).ConfigureAwait(false));
        var fps = MpvJson.ToDouble(await _client!.GetPropertyAsync(MpvProperties.ContainerFps).ConfigureAwait(false));
        var mediaTitle = MpvJson.ToStringValue(await _client!.GetPropertyAsync(MpvProperties.MediaTitle).ConfigureAwait(false));
        var fileFormat = MpvJson.ToStringValue(await _client!.GetPropertyAsync(MpvProperties.FileFormat).ConfigureAwait(false));
        var fileSize = MpvJson.ToLong(await _client!.GetPropertyAsync(MpvProperties.FileSize).ConfigureAwait(false));
        var videoCodec = MpvJson.ToStringValue(await _client!.GetPropertyAsync(MpvProperties.VideoCodec).ConfigureAwait(false));
        var audioCodec = MpvJson.ToStringValue(await _client!.GetPropertyAsync(MpvProperties.AudioCodec).ConfigureAwait(false));
        var videoBitrate = MpvJson.ToLong(await _client!.GetPropertyAsync(MpvProperties.VideoBitrate).ConfigureAwait(false));
        var audioBitrate = MpvJson.ToLong(await _client!.GetPropertyAsync(MpvProperties.AudioBitrate).ConfigureAwait(false));
        var hwdec = MpvJson.ToStringValue(await _client!.GetPropertyAsync(MpvProperties.HwdecCurrent).ConfigureAwait(false));
        var chapterData = await _client!.GetPropertyAsync(MpvProperties.ChapterList).ConfigureAwait(false);
        var metadataData = await _client!.GetPropertyAsync(MpvProperties.Metadata).ConfigureAwait(false);

        var metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (metadataData is { ValueKind: JsonValueKind.Object } metadataObject)
        {
            foreach (var property in metadataObject.EnumerateObject())
            {
                metadata[property.Name] = property.Value.ValueKind == JsonValueKind.String
                    ? property.Value.GetString() ?? string.Empty
                    : property.Value.ToString();
            }
        }

        fps ??= tracks.FirstOrDefault(t => t.Kind == TrackKind.Video)?.Fps;
        width ??= tracks.FirstOrDefault(t => t.Kind == TrackKind.Video)?.Width;
        height ??= tracks.FirstOrDefault(t => t.Kind == TrackKind.Video)?.Height;
        videoCodec ??= tracks.FirstOrDefault(t => t.Kind == TrackKind.Video)?.Codec;
        audioCodec ??= tracks.FirstOrDefault(t => t.Kind == TrackKind.Audio)?.Codec;

        return new MediaInfo
        {
            FilePath = path,
            Title = string.IsNullOrWhiteSpace(mediaTitle) ? Path.GetFileName(path) : mediaTitle!,
            FileFormat = fileFormat,
            Duration = duration,
            FileSize = fileSize,
            VideoWidth = width,
            VideoHeight = height,
            Fps = fps,
            VideoCodec = videoCodec,
            VideoBitrate = videoBitrate,
            AudioCodec = audioCodec,
            AudioBitrate = audioBitrate,
            HardwareDecoder = hwdec,
            ChapterCount = chapterData is { ValueKind: JsonValueKind.Array } chapters ? chapters.GetArrayLength() : 0,
            Tracks = tracks,
            Metadata = metadata
        };
    }

    public async Task<OsdDimensions> GetOsdDimensionsAsync()
    {
        var data = await GetPropertyAsync(MpvProperties.OsdDimensions).ConfigureAwait(false);
        if (data is not { ValueKind: JsonValueKind.Object } element)
        {
            return default;
        }

        double Get(string name)
            => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
                ? value.GetDouble()
                : 0;

        var w = Get("w");
        var h = Get("h");
        var mt = Get("mt");
        var mb = Get("mb");
        var ml = Get("ml");
        var mr = Get("mr");
        return new OsdDimensions(w, h, ml, mt, Math.Max(0, w - ml - mr), Math.Max(0, h - mt - mb));
    }

    public async Task<double?> GetTimePosAsync()
        => MpvJson.ToDouble(await GetPropertyAsync(MpvProperties.TimePos).ConfigureAwait(false));

    public async Task<double?> GetDurationAsync()
        => MpvJson.ToDouble(await GetPropertyAsync(MpvProperties.Duration).ConfigureAwait(false));

    public async Task<bool?> GetPausedAsync()
        => MpvJson.ToBool(await GetPropertyAsync(MpvProperties.Pause).ConfigureAwait(false));

    public JsonElement? GetLatestProperty(string name)
    {
        lock (_stateSync)
        {
            return _latest.TryGetValue(name, out var value) ? value : null;
        }
    }

    private void EnsureStarted()
    {
        if (!IsRunning)
        {
            throw new MpvException("Silnik mpv nie jest uruchomiony.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        await ShutdownAsync().ConfigureAwait(false);
        _startGate.Dispose();
        _loadGate.Dispose();
    }
}

public readonly record struct OsdDimensions(double WindowWidth, double WindowHeight, double MarginLeft, double MarginTop, double VideoWidth, double VideoHeight)
{
    public bool IsValid => VideoWidth > 0 && VideoHeight > 0;

    public double VideoLeft => MarginLeft;
    public double VideoTop => MarginTop;
    public double VideoRight => MarginLeft + VideoWidth;
    public double VideoBottom => MarginTop + VideoHeight;
}
