using System.Diagnostics;
using System.Threading.Channels;
using LumenPlayer.Core.Services;
using LumenPlayer.Core.Transcription;

namespace LumenPlayer.Engine.Transcription;

public enum LiveTranscriptionState
{
    Stopped,
    Starting,
    Running,
    Completed,
    Error
}

public sealed class LiveTranscriptionStatus
{
    public LiveTranscriptionState State { get; init; }
    public double Position { get; init; }
    public double LagSeconds { get; init; }
    public int QueueLength { get; init; }
    public int DroppedWindows { get; init; }
    public double ProcessedSeconds { get; init; }
    public double RealtimeFactor { get; init; }
    public string? Language { get; init; }
    public string? Message { get; init; }
    public bool IsWorking { get; init; }
}

public readonly record struct PlaybackSnapshot(double Position, bool IsPaused, double Speed);

public delegate PlaybackSnapshot PlaybackSnapshotProvider();

public sealed class LiveTranscriptionOptions
{
    public required string MediaPath { get; init; }
    public required string FfmpegPath { get; init; }
    public required string WorkerPath { get; init; }
    public required string ModelPath { get; init; }
    public int FfmpegStreamIndex { get; init; } = -1;
    public int AudioOrdinal { get; init; }
    public double StartPosition { get; init; }
    public string Language { get; init; } = "auto";
    public int Threads { get; init; } = 4;
    public bool EmitPartials { get; init; } = true;
    public ProcessPriorityClass Priority { get; init; } = ProcessPriorityClass.BelowNormal;
    public double ReadAheadSeconds { get; init; } = 12;
}

/// <summary>
/// Łączy ffmpeg (dekodowanie wybranej ścieżki), VAD i whisper.cpp w jeden
/// strumień transkrypcji zsynchronizowany z czasem materiału. Cała praca
/// odbywa się poza wątkiem interfejsu, a każdy błąd kończy się tylko
/// zatrzymaniem transkrypcji — nigdy odtwarzacza.
/// </summary>
public sealed class LiveTranscriptionService : IAsyncDisposable
{
    private const int MaxQueuedFinals = 4;

    private readonly IAppLogger _logger;
    private readonly object _sync = new();
    private readonly object _seekSync = new();

    private LiveTranscriptionOptions? _options;
    private PlaybackSnapshotProvider? _provider;
    private WhisperWorker? _worker;
    private TranscriptBuilder _builder = new();
    private SpeechSegmenter _segmenter = new();
    private Channel<WindowRequest>? _finals;
    private SemaphoreSlim? _workAvailable;
    private WindowRequest? _partialRequest;
    private CancellationTokenSource? _lifetime;
    private CancellationTokenSource? _run;
    private Task? _decodeTask;
    private Task? _processTask;

    private LiveTranscriptionState _state = LiveTranscriptionState.Stopped;
    private int _generation;
    private int _dropped;
    private int _restartRequested;
    private double _restartPosition;
    private double _processedSeconds;
    private double _processingSeconds;
    private string? _language;
    private string? _error;
    private bool _working;
    private long _lastStatusAt;
    private PlaybackSnapshot? _lastPlayback;
    private long _lastPlaybackAt;
    private int _disposed;

    public LiveTranscriptionService(IAppLogger logger)
    {
        _logger = logger;
    }

    public event EventHandler<TranscriptSnapshot>? SegmentsChanged;
    public event EventHandler<LiveTranscriptionStatus>? StatusChanged;
    public event EventHandler<string>? Failed;

    public LiveTranscriptionState State
    {
        get
        {
            lock (_sync) return _state;
        }
    }

    public bool IsRunning => State is LiveTranscriptionState.Starting or LiveTranscriptionState.Running;

    public TranscriptSnapshot Snapshot => _builder.Snapshot();

    public async Task StartAsync(
        LiveTranscriptionOptions options,
        PlaybackSnapshotProvider provider,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        await StopAsync().ConfigureAwait(false);

        Validate(options);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_sync)
        {
            _options = options;
            _provider = provider;
            _builder = new TranscriptBuilder();
            _segmenter = new SpeechSegmenter(new SpeechSegmenterOptions
            {
                EmitPartialResults = options.EmitPartials
            });
            _finals = Channel.CreateBounded<WindowRequest>(new BoundedChannelOptions(MaxQueuedFinals)
            {
                SingleReader = true,
                SingleWriter = true,
                FullMode = BoundedChannelFullMode.Wait
            });
            _workAvailable = new SemaphoreSlim(0);
            _partialRequest = null;
            _lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _state = LiveTranscriptionState.Starting;
            _generation = 0;
            _dropped = 0;
            _restartRequested = 0;
            _restartPosition = Math.Max(0, options.StartPosition);
            _processedSeconds = 0;
            _processingSeconds = 0;
            _language = options.Language == TranscriptionLanguageCatalog.AutomaticCode ? null : options.Language;
            _error = null;
            _working = false;
            _lastPlayback = null;
            _lastPlaybackAt = 0;
        }

        _logger.Info(
            $"Live Transcription: start (model: {Path.GetFileName(options.ModelPath)}, język: {options.Language}, " +
            $"ścieżka ffmpeg: {options.FfmpegStreamIndex}, od {options.StartPosition:0.0} s).");
        EmitStatus(force: true);

        var worker = new WhisperWorker(
            options.WorkerPath,
            options.ModelPath,
            options.Language,
            options.Threads,
            options.Priority,
            _logger);
        worker.Failed += OnWorkerFailed;

        lock (_sync)
        {
            _worker = worker;
        }

        try
        {
            await worker.StartAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await StopAsync().ConfigureAwait(false);
            var message = ex is WhisperWorkerException
                ? ex.Message
                : $"Nie można uruchomić whisper.cpp: {ex.Message}";
            lock (_sync)
            {
                _state = LiveTranscriptionState.Error;
                _error = message;
            }

            _logger.Error("Live Transcription: nie można uruchomić silnika.", ex);
            EmitStatus(force: true);
            throw new InvalidOperationException(message, ex);
        }

        CancellationToken token;
        lock (_sync)
        {
            if (_lifetime is null)
            {
                throw new InvalidOperationException("Transkrypcja została zatrzymana podczas uruchamiania.");
            }

            _state = LiveTranscriptionState.Running;
            token = _lifetime.Token;
        }

        _decodeTask = Task.Run(() => DecodeLoopAsync(token), CancellationToken.None);
        _processTask = Task.Run(() => ProcessLoopAsync(token), CancellationToken.None);

        EmitSnapshot();
        EmitStatus(force: true);
    }

    /// <summary>Informuje o skoku pozycji (seek, pętla, zmiana materiału).</summary>
    public void NotifySeek(double position)
    {
        CancellationToken token;
        Task? restartTask = null;
        lock (_sync)
        {
            if (_options is null || _state is LiveTranscriptionState.Stopped or LiveTranscriptionState.Error)
            {
                return;
            }

            _restartPosition = Math.Max(0, position);
            Interlocked.Exchange(ref _restartRequested, 1);
            // Wyniki po nowej pozycji (np. po przewinięciu wstecz) są nieaktualne.
            _builder.RemoveAfter(Math.Max(0, position) + 0.05);
            _builder.ClearPartial();
            try
            {
                _run?.Cancel();
            }
            catch
            {
                // ignore
            }

            if (_state == LiveTranscriptionState.Completed && _lifetime is { IsCancellationRequested: false } lifetime)
            {
                _state = LiveTranscriptionState.Running;
                token = lifetime.Token;
                restartTask = Task.Run(() => DecodeLoopAsync(token), CancellationToken.None);
                _decodeTask = restartTask;
            }
            else
            {
                token = default;
            }
        }

        if (restartTask is not null || token != default)
        {
            _logger.Info($"Live Transcription: restart od {position:0.0} s.");
        }

        EmitSnapshot();
        EmitStatus(force: true);
    }

    public async Task ChangeLanguageAsync(string language)
    {
        var worker = _worker;
        if (worker is null) return;

        var code = TranscriptionLanguageCatalog.ToWhisperCode(language);
        try
        {
            await worker.SetLanguageAsync(code, CancellationToken.None).ConfigureAwait(false);
            lock (_sync)
            {
                _language = code == TranscriptionLanguageCatalog.AutomaticCode ? null : code;
            }

            EmitStatus(force: true);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Live Transcription: nie można zmienić języka: {ex.Message}");
        }
    }

    public async Task StopAsync()
    {
        CancellationTokenSource? lifetime;
        Task? decode;
        Task? process;
        WhisperWorker? worker;

        lock (_sync)
        {
            lifetime = _lifetime;
            decode = _decodeTask;
            process = _processTask;
            worker = _worker;
            _lifetime = null;
            _decodeTask = null;
            _processTask = null;
            _worker = null;
            _options = null;
            _provider = null;
            _finals = null;
            _workAvailable = null;
            _partialRequest = null;
            _state = LiveTranscriptionState.Stopped;
            _working = false;
            _error = null;
            _lastPlayback = null;

            try
            {
                _run?.Cancel();
            }
            catch
            {
                // ignore
            }

            try
            {
                lifetime?.Cancel();
            }
            catch
            {
                // ignore
            }
        }

        if (worker is not null)
        {
            await worker.DisposeAsync().ConfigureAwait(false);
        }

        await WaitForTaskAsync(decode).ConfigureAwait(false);
        await WaitForTaskAsync(process).ConfigureAwait(false);
        lifetime?.Dispose();
        EmitStatus(force: true);
    }

    private void Validate(LiveTranscriptionOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.MediaPath) || !File.Exists(options.MediaPath))
        {
            throw new InvalidOperationException("Brak odtwarzanego materiału do transkrypcji.");
        }

        if (!File.Exists(options.FfmpegPath))
        {
            throw new InvalidOperationException(
                "Brak ffmpeg. Umieść ffmpeg.exe w runtime\\ffmpeg (lub tools\\ffmpeg.exe) — służy do odczytu audio z materiału.");
        }

        if (!File.Exists(options.WorkerPath))
        {
            throw new InvalidOperationException(
                "Brak silnika whisper.cpp (runtime\\whisper\\lumen-whisper.exe). Uruchom scripts/fetch-whisper.ps1.");
        }

        if (!File.Exists(options.ModelPath))
        {
            throw new InvalidOperationException(
                $"Brak modelu whisper: {options.ModelPath}. Pobierz model w panelu Napisy → Live Transcription.");
        }
    }

    private async Task DecodeLoopAsync(CancellationToken cancellationToken)
    {
        var options = _options;
        if (options is null) return;

        var nextStart = Math.Max(0, options.StartPosition);
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var generation = Interlocked.Increment(ref _generation);
                DrainPending();

                lock (_sync)
                {
                    _builder.ClearPartial();
                }

                _segmenter.Reset(nextStart);

                CancellationTokenSource run;
                lock (_sync)
                {
                    run = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    _run = run;
                    Interlocked.Exchange(ref _restartRequested, 0);
                }

                var ended = false;
                var decoder = FfmpegAudioSource.Start(
                    options.FfmpegPath,
                    options.MediaPath,
                    options.FfmpegStreamIndex,
                    options.AudioOrdinal,
                    nextStart,
                    _logger);

                try
                {
                    var buffer = new byte[FfmpegAudioSource.SampleRate * FfmpegAudioSource.BytesPerSample];
                    long bytesRead = 0;

                    while (!run.IsCancellationRequested)
                    {
                        var playback = SafePlayback();
                        if (playback is { } snapshot)
                        {
                            if (DetectDiscontinuity(snapshot))
                            {
                                RequestRestart(snapshot.Position);
                                break;
                            }

                            if (snapshot.IsPaused)
                            {
                                await Task.Delay(80, run.Token).ConfigureAwait(false);
                                EmitStatus(force: false);
                                continue;
                            }

                            var decodedEnd = nextStart + (bytesRead / (double)(FfmpegAudioSource.SampleRate * FfmpegAudioSource.BytesPerSample));
                            if (decodedEnd - snapshot.Position > options.ReadAheadSeconds)
                            {
                                await Task.Delay(120, run.Token).ConfigureAwait(false);
                                EmitStatus(force: false);
                                continue;
                            }
                        }

                        var read = await decoder.ReadAsync(buffer, run.Token).ConfigureAwait(false);
                        if (read == 0)
                        {
                            ended = true;
                            _logger.Info(
                                $"ffmpeg: koniec strumienia po {bytesRead / (double)(FfmpegAudioSource.SampleRate * FfmpegAudioSource.BytesPerSample):0.0} s " +
                                $"(kod {decoder.ExitCode?.ToString() ?? "?"}). {decoder.StderrTail}");
                            break;
                        }

                        read &= ~1;
                        if (read == 0) continue;

                        var samples = new short[read / 2];
                        Buffer.BlockCopy(buffer, 0, samples, 0, read);
                        var startTime = nextStart + (bytesRead / (double)(FfmpegAudioSource.SampleRate * FfmpegAudioSource.BytesPerSample));
                        bytesRead += read;

                        foreach (var window in _segmenter.Append(samples))
                        {
                            Submit(window, generation);
                        }

                        EmitStatus(force: false);
                    }
                }
                catch (OperationCanceledException)
                {
                    // seek lub zatrzymanie
                }
                catch (Exception ex) when (ex is IOException or ObjectDisposedException)
                {
                    if (!run.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
                    {
                        throw new InvalidOperationException(
                            "Nie można odczytać audio z materiału (ffmpeg). " + decoder.StderrTail, ex);
                    }
                }
                finally
                {
                    await decoder.DisposeAsync().ConfigureAwait(false);
                    lock (_sync)
                    {
                        if (ReferenceEquals(_run, run)) _run = null;
                    }

                    run.Dispose();
                }

                if (cancellationToken.IsCancellationRequested) break;

                if (ended)
                {
                    var tail = _segmenter.Flush();
                    if (tail is not null)
                    {
                        Submit(tail, generation);
                    }

                    _logger.Info("Live Transcription: koniec materiału, oczekiwanie na ostatnie wyniki.");
                    if (await CompleteAfterDrainAsync(cancellationToken).ConfigureAwait(false))
                    {
                        break;
                    }
                }

                if (Interlocked.CompareExchange(ref _restartRequested, 0, 0) == 0)
                {
                    break;
                }

                nextStart = Math.Max(0, Volatile.Read(ref _restartPosition));
            }
        }
        catch (OperationCanceledException)
        {
            // normalne zatrzymanie
        }
        catch (Exception ex)
        {
            Fail(ex, ex.Message);
        }
    }

    private async Task ProcessLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                WindowRequest? request = null;
                var queue = _finals;
                if (queue is not null && queue.Reader.TryRead(out var final))
                {
                    request = final;
                }
                else
                {
                    request = Interlocked.Exchange(ref _partialRequest, null);
                }

                if (request is null)
                {
                    var signal = _workAvailable;
                    if (signal is null) break;
                    await signal.WaitAsync(TimeSpan.FromMilliseconds(150), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (request.Generation != Volatile.Read(ref _generation)) continue;

                var worker = _worker;
                if (worker is null) break;

                SetWorking(true);
                try
                {
                    var result = await worker.TranscribeAsync(request.Window.Samples, cancellationToken)
                        .ConfigureAwait(false);
                    if (request.Generation != Volatile.Read(ref _generation)) continue;
                    ApplyResult(request, result);
                }
                finally
                {
                    SetWorking(false);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // normalne zatrzymanie
        }
        catch (Exception ex)
        {
            Fail(ex, ex.Message);
        }
    }

    private void Submit(AudioWindow window, int generation)
    {
        if (window.Samples.Length == 0) return;
        var request = new WindowRequest(window, generation);
        if (window.IsFinal)
        {
            var queue = _finals;
            if (queue is null || !queue.Writer.TryWrite(request))
            {
                Interlocked.Increment(ref _dropped);
            }
        }
        else
        {
            Interlocked.Exchange(ref _partialRequest, request);
        }

        _workAvailable?.Release();
    }

    private void ApplyResult(WindowRequest request, WhisperResult result)
    {
        var window = request.Window;
        lock (_sync)
        {
            _processedSeconds += window.Duration;
            _processingSeconds += Math.Max(0, result.ElapsedMs) / 1000.0;
        }

        if (!string.IsNullOrWhiteSpace(result.Language))
        {
            lock (_sync)
            {
                _language = result.Language;
            }
        }

        var segments = new List<TranscriptSegment>(result.Segments.Count);
        foreach (var segment in result.Segments)
        {
            var start = window.Start + (segment.StartMs / 1000.0);
            var end = window.Start + (segment.EndMs / 1000.0);
            start = Math.Clamp(start, window.Start, window.End);
            end = Math.Clamp(end, start, window.End);
            if (end <= start) end = Math.Min(window.End, start + 0.4);
            segments.Add(new TranscriptSegment(start, end, segment.Text));
        }

        bool changed;
        if (window.IsFinal)
        {
            changed = _builder.AddFinal(segments);
        }
        else
        {
            changed = _builder.SetPartial(CombinePartial(segments));
        }

        if (changed)
        {
            EmitSnapshot();
        }

        EmitStatus(force: window.IsFinal);
    }

    private static TranscriptSegment? CombinePartial(IReadOnlyList<TranscriptSegment> segments)
    {
        if (segments.Count == 0) return null;
        var parts = new List<string>(segments.Count);
        foreach (var segment in segments)
        {
            var text = TranscriptText.Clean(segment.Text);
            if (text.Length > 0) parts.Add(text);
        }

        if (parts.Count == 0) return null;
        var start = segments[0].Start;
        var end = segments[^1].End;
        return new TranscriptSegment(start, Math.Max(end, start + 0.5), string.Join(' ', parts));
    }

    /// <summary>
    /// Czeka, aż whisper przetworzy wszystkie okna z końca materiału, i dopiero
    /// wtedy ogłasza zakończenie — inaczej ostatnie fragmenty nie trafiłyby do napisów.
    /// </summary>
    private async Task<bool> CompleteAfterDrainAsync(CancellationToken cancellationToken)
    {
        var deadline = Environment.TickCount64 + 120_000;
        while (!cancellationToken.IsCancellationRequested && Environment.TickCount64 < deadline)
        {
            // Seek w trakcie oczekiwania na ostatnie wyniki anuluje zakończenie.
            if (Volatile.Read(ref _restartRequested) != 0)
            {
                return false;
            }

            bool pending;
            lock (_sync)
            {
                pending = _working
                          || _partialRequest is not null
                          || (_finals?.Reader.Count ?? 0) > 0;
            }

            if (!pending) break;
            await Task.Delay(50, cancellationToken).ConfigureAwait(false);
        }

        MarkCompleted();
        return true;
    }

    private void MarkCompleted()
    {
        lock (_sync)
        {
            if (_state != LiveTranscriptionState.Running) return;
            _state = LiveTranscriptionState.Completed;
            _working = false;
        }

        EmitStatus(force: true);
        EmitSnapshot();
    }

    private void RequestRestart(double position)
    {
        Volatile.Write(ref _restartPosition, Math.Max(0, position));
        Interlocked.Exchange(ref _restartRequested, 1);
        try
        {
            _run?.Cancel();
        }
        catch
        {
            // ignore
        }
    }

    private bool DetectDiscontinuity(PlaybackSnapshot current)
    {
        var now = Stopwatch.GetTimestamp();
        lock (_seekSync)
        {
            if (_lastPlayback is not { } last)
            {
                _lastPlayback = current;
                _lastPlaybackAt = now;
                return false;
            }

            var elapsed = (now - _lastPlaybackAt) / (double)Stopwatch.Frequency;
            _lastPlayback = current;
            _lastPlaybackAt = now;

            if (current.IsPaused || last.IsPaused || elapsed <= 0.02) return false;

            var expected = last.Position + (elapsed * Math.Max(0.1, last.Speed));
            var tolerance = Math.Max(1.5, 0.75 * Math.Max(1.0, current.Speed));
            if (Math.Abs(current.Position - expected) > tolerance) return true;
            return current.Position < last.Position - 0.6;
        }
    }

    private PlaybackSnapshot? SafePlayback()
    {
        var provider = _provider;
        if (provider is null) return null;
        try
        {
            return provider();
        }
        catch
        {
            return null;
        }
    }

    private void DrainPending()
    {
        var queue = _finals;
        if (queue is not null)
        {
            while (queue.Reader.TryRead(out _))
            {
                // odrzucamy nieaktualne okna
            }
        }

        Interlocked.Exchange(ref _partialRequest, null);
        _workAvailable?.Release();
    }

    private void OnWorkerFailed(object? sender, string message) =>
        Fail(new WhisperWorkerException(message), message);

    private void Fail(Exception exception, string? message = null)
    {
        string text;
        lock (_sync)
        {
            if (_state is LiveTranscriptionState.Stopped or LiveTranscriptionState.Error) return;
            _state = LiveTranscriptionState.Error;
            _working = false;
            _error = message ?? exception.Message;
            text = _error!;
            try
            {
                _lifetime?.Cancel();
            }
            catch
            {
                // ignore
            }

            try
            {
                _run?.Cancel();
            }
            catch
            {
                // ignore
            }
        }

        _logger.Error("Live Transcription: błąd transkrypcji.", exception);
        EmitStatus(force: true);
        try
        {
            Failed?.Invoke(this, text);
        }
        catch
        {
            // ignore
        }
    }

    private void SetWorking(bool working)
    {
        lock (_sync)
        {
            if (_working == working) return;
            _working = working;
        }

        EmitStatus(force: true);
    }

    private void EmitSnapshot()
    {
        try
        {
            SegmentsChanged?.Invoke(this, _builder.Snapshot());
        }
        catch (Exception ex)
        {
            _logger.Warn($"Live Transcription: błąd subskrybenta segmentów: {ex.Message}");
        }
    }

    private void EmitStatus(bool force)
    {
        var now = Environment.TickCount64;
        if (!force && now - Interlocked.Read(ref _lastStatusAt) < 400) return;
        Interlocked.Exchange(ref _lastStatusAt, now);

        LiveTranscriptionStatus status;
        lock (_sync)
        {
            var queueLength = 0;
            try
            {
                queueLength = _finals?.Reader.Count ?? 0;
            }
            catch
            {
                // ignore
            }

            if (_partialRequest is not null) queueLength++;

            var position = 0.0;
            var lag = 0.0;
            var playback = SafePlayback();
            if (playback is { } snapshot)
            {
                position = snapshot.Position;
                if (_state == LiveTranscriptionState.Running && !snapshot.IsPaused)
                {
                    lag = Math.Max(0, snapshot.Position - _builder.LastFinalEnd);
                }
            }

            status = new LiveTranscriptionStatus
            {
                State = _state,
                Position = position,
                LagSeconds = lag,
                QueueLength = queueLength,
                DroppedWindows = Volatile.Read(ref _dropped),
                ProcessedSeconds = _processedSeconds,
                RealtimeFactor = _processedSeconds > 0 ? _processingSeconds / _processedSeconds : 0,
                Language = _language,
                Message = _error,
                IsWorking = _working || queueLength > 0
            };
        }

        try
        {
            StatusChanged?.Invoke(this, status);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Live Transcription: błąd subskrybenta statusu: {ex.Message}");
        }
    }

    private static async Task WaitForTaskAsync(Task? task)
    {
        if (task is null) return;
        try
        {
            await task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        }
        catch
        {
            // Zatrzymanie nie może rzucać.
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        await StopAsync().ConfigureAwait(false);
    }

    private sealed record WindowRequest(AudioWindow Window, int Generation);
}
