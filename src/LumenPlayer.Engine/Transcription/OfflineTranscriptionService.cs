using System.Diagnostics;
using LumenPlayer.Core.Services;
using LumenPlayer.Core.Transcription;

namespace LumenPlayer.Engine.Transcription;

public enum OfflineTranscriptionState
{
    Idle,
    Running,
    Completed,
    Cancelled,
    Error
}

public sealed class OfflineTranscriptionStatus
{
    public OfflineTranscriptionState State { get; init; }
    public double PositionSeconds { get; init; }
    public double DurationSeconds { get; init; }
    public double Progress { get; init; }
    public int SegmentCount { get; init; }
    public string? Language { get; init; }
    public string? Message { get; init; }
    public string Preview { get; init; } = string.Empty;
    public bool IsWorking => State == OfflineTranscriptionState.Running;
}

public sealed class OfflineTranscriptionOptions
{
    public required string MediaPath { get; init; }
    public required string FfmpegPath { get; init; }
    public required string WorkerPath { get; init; }
    public required string ModelPath { get; init; }
    public required string OutputPath { get; init; }
    public int FfmpegStreamIndex { get; init; } = -1;
    public int AudioOrdinal { get; init; }
    public string Language { get; init; } = "auto";
    public int Threads { get; init; } = 4;
    public ProcessPriorityClass Priority { get; init; } = ProcessPriorityClass.BelowNormal;
    public double DurationSeconds { get; init; }
}

public sealed class OfflineTranscriptionResult
{
    public bool Success { get; init; }
    public bool Cancelled { get; init; }
    public string OutputPath { get; init; } = string.Empty;
    public int SegmentCount { get; init; }
    public string? Language { get; init; }
    public string? Error { get; init; }
    public TranscriptSnapshot Snapshot { get; init; } = TranscriptSnapshot.Empty;
}

/// <summary>
/// Transkrypcja całego materiału przed odtwarzaniem. Dekoduje audio od początku
/// do końca przez ffmpeg, dzieli je VAD-em i kolejno rozpoznaje w whisper.cpp.
/// Wynik jest zapisywany jako gotowy plik SRT, więc odtwarzanie nie zużywa CPU
/// na rozpoznawanie mowy i nie ma opóźnienia napisów.
/// </summary>
public sealed class OfflineTranscriptionService : IAsyncDisposable
{
    private readonly IAppLogger _logger;
    private readonly object _sync = new();

    private CancellationTokenSource? _lifetime;
    private TranscriptBuilder _builder = new();
    private OfflineTranscriptionStatus _status = new() { State = OfflineTranscriptionState.Idle };
    private int _running;
    private int _disposed;
    private long _lastStatusAt;

    public OfflineTranscriptionService(IAppLogger logger)
    {
        _logger = logger;
    }

    public event EventHandler<OfflineTranscriptionStatus>? StatusChanged;

    public OfflineTranscriptionStatus Status
    {
        get
        {
            lock (_sync) return _status;
        }
    }

    public TranscriptSnapshot Snapshot
    {
        get
        {
            lock (_sync) return _builder.Snapshot();
        }
    }

    public bool IsRunning => Volatile.Read(ref _running) != 0;

    /// <summary>Czeka, aż bieżące przygotowanie napisów się zakończy lub zostanie anulowane.</summary>
    public async Task WaitForIdleAsync(CancellationToken cancellationToken = default)
    {
        while (IsRunning)
        {
            await Task.Delay(50, cancellationToken).ConfigureAwait(false);
        }
    }

    public void Cancel()
    {
        CancellationTokenSource? lifetime;
        lock (_sync)
        {
            lifetime = _lifetime;
        }

        try
        {
            lifetime?.Cancel();
        }
        catch
        {
            // Anulowanie nie może rzucać.
        }
    }

    public async Task<OfflineTranscriptionResult> RunAsync(
        OfflineTranscriptionOptions options,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);

        if (Interlocked.Exchange(ref _running, 1) != 0)
        {
            return new OfflineTranscriptionResult
            {
                Error = "Transkrypcja wstępna już trwa."
            };
        }

        CancellationTokenSource lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lock (_sync)
        {
            _builder = new TranscriptBuilder();
            _lifetime = lifetime;
            _status = new OfflineTranscriptionStatus
            {
                State = OfflineTranscriptionState.Running,
                DurationSeconds = Math.Max(0, options.DurationSeconds),
                Preview = "Przygotowywanie napisów…"
            };
        }

        EmitStatus(force: true);
        var token = lifetime.Token;
        var worker = new WhisperWorker(
            options.WorkerPath,
            options.ModelPath,
            options.Language,
            options.Threads,
            options.Priority,
            _logger);

        FfmpegAudioSource? decoder = null;
        try
        {
            Validate(options);
            _logger.Info(
                $"Transkrypcja wstępna: start (model: {Path.GetFileName(options.ModelPath)}, " +
                $"materiał: {Path.GetFileName(options.MediaPath)}, czas: {options.DurationSeconds:0.0} s).");

            await worker.StartAsync(token).ConfigureAwait(false);

            decoder = FfmpegAudioSource.Start(
                options.FfmpegPath,
                options.MediaPath,
                options.FfmpegStreamIndex,
                options.AudioOrdinal,
                startPosition: 0,
                _logger);

            var segmenter = new SpeechSegmenter(new SpeechSegmenterOptions
            {
                EmitPartialResults = false
            });
            segmenter.Reset(0);

            var buffer = new byte[FfmpegAudioSource.SampleRate * FfmpegAudioSource.BytesPerSample];
            long bytesRead = 0;
            string? language = null;

            while (!token.IsCancellationRequested)
            {
                var read = await decoder.ReadAsync(buffer, token).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                read &= ~1;
                if (read == 0) continue;

                var samples = new short[read / 2];
                Buffer.BlockCopy(buffer, 0, samples, 0, read);
                bytesRead += read;

                foreach (var window in segmenter.Append(samples))
                {
                    if (!window.IsFinal) continue;
                    language = await ProcessWindowAsync(worker, window, language, options.DurationSeconds, token)
                        .ConfigureAwait(false);
                }
            }

            token.ThrowIfCancellationRequested();

            var tail = segmenter.Flush();
            if (tail is not null)
            {
                language = await ProcessWindowAsync(worker, tail, language, options.DurationSeconds, token)
                    .ConfigureAwait(false);
            }

            TranscriptSnapshot snapshot;
            lock (_sync) snapshot = _builder.Snapshot();
            var decodedSeconds = bytesRead / (double)(FfmpegAudioSource.SampleRate * FfmpegAudioSource.BytesPerSample);
            var position = Math.Max(decodedSeconds, snapshot.End);

            if (snapshot.Segments.Count == 0)
            {
                SetState(OfflineTranscriptionState.Completed, position, snapshot, language,
                    "Nie rozpoznano mowy w materiale.");
                return new OfflineTranscriptionResult
                {
                    Success = false,
                    OutputPath = options.OutputPath,
                    SegmentCount = 0,
                    Language = language,
                    Error = "Nie rozpoznano mowy w materiale.",
                    Snapshot = snapshot
                };
            }

            Directory.CreateDirectory(Path.GetDirectoryName(options.OutputPath) ?? ".");
            SubtitleExporter.Save(options.OutputPath, snapshot.Segments, SubtitleFormat.Srt);
            SetState(OfflineTranscriptionState.Completed, position, snapshot, language, null);
            _logger.Info(
                $"Transkrypcja wstępna: gotowe, {snapshot.Segments.Count} fragmentów → {options.OutputPath}.");

            return new OfflineTranscriptionResult
            {
                Success = true,
                OutputPath = options.OutputPath,
                SegmentCount = snapshot.Segments.Count,
                Language = language,
                Snapshot = snapshot
            };
        }
        catch (OperationCanceledException)
        {
            _logger.Info("Transkrypcja wstępna: anulowana.");
            TryDeleteOutput(options.OutputPath);
            TranscriptSnapshot snapshot;
            lock (_sync) snapshot = _builder.Snapshot();
            SetState(OfflineTranscriptionState.Cancelled, 0, snapshot, null, "Anulowano.");
            return new OfflineTranscriptionResult
            {
                Cancelled = true,
                OutputPath = options.OutputPath,
                SegmentCount = snapshot.FinalCount,
                Snapshot = snapshot,
                Error = "Anulowano."
            };
        }
        catch (Exception ex)
        {
            _logger.Error("Transkrypcja wstępna: błąd.", ex);
            TryDeleteOutput(options.OutputPath);
            TranscriptSnapshot snapshot;
            lock (_sync) snapshot = _builder.Snapshot();
            SetState(OfflineTranscriptionState.Error, 0, snapshot, null, ex.Message);
            return new OfflineTranscriptionResult
            {
                OutputPath = options.OutputPath,
                SegmentCount = snapshot.FinalCount,
                Snapshot = snapshot,
                Error = ex.Message
            };
        }
        finally
        {
            if (decoder is not null)
            {
                try
                {
                    await decoder.DisposeAsync().ConfigureAwait(false);
                }
                catch
                {
                    // ignore
                }
            }

            try
            {
                await worker.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
                // ignore
            }

            lock (_sync)
            {
                if (ReferenceEquals(_lifetime, lifetime)) _lifetime = null;
            }

            lifetime.Dispose();
            Interlocked.Exchange(ref _running, 0);
        }
    }

    private async Task<string?> ProcessWindowAsync(
        WhisperWorker worker,
        AudioWindow window,
        string? language,
        double durationSeconds,
        CancellationToken cancellationToken)
    {
        var result = await worker.TranscribeAsync(window.Samples, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(result.Language))
        {
            language = result.Language;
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

        TranscriptSnapshot snapshot;
        lock (_sync)
        {
            _builder.AddFinal(segments);
            snapshot = _builder.Snapshot();
        }

        // Postęp aktualizujemy także dla okien bez rozpoznanej mowy (cisza),
        // żeby pasek nie zatrzymywał się na długich fragmentach bez dialogów.
        SetState(
            OfflineTranscriptionState.Running,
            window.End,
            snapshot,
            language,
            null,
            durationSeconds);

        return language;
    }

    private void SetState(
        OfflineTranscriptionState state,
        double position,
        TranscriptSnapshot snapshot,
        string? language,
        string? message,
        double durationSeconds = 0)
    {
        lock (_sync)
        {
            var duration = durationSeconds > 0 ? durationSeconds : _status.DurationSeconds;
            _status = new OfflineTranscriptionStatus
            {
                State = state,
                PositionSeconds = Math.Max(0, position),
                DurationSeconds = duration,
                Progress = duration > 0 ? Math.Clamp(position / duration, 0, 1) : 0,
                SegmentCount = snapshot.FinalCount,
                Language = language,
                Message = message,
                Preview = BuildPreview(snapshot, state)
            };
        }

        EmitStatus(force: true);
    }

    private static string BuildPreview(TranscriptSnapshot snapshot, OfflineTranscriptionState state)
    {
        if (snapshot.Segments.Count > 0)
        {
            var parts = new List<string>(2);
            for (var i = Math.Max(0, snapshot.Segments.Count - 2); i < snapshot.Segments.Count; i++)
            {
                var text = TranscriptText.Clean(snapshot.Segments[i].Text);
                if (text.Length > 0) parts.Add(text);
            }

            if (parts.Count > 0) return string.Join(' ', parts);
        }

        return state switch
        {
            OfflineTranscriptionState.Running => "Analizowanie mowy…",
            OfflineTranscriptionState.Completed => "Napisy gotowe.",
            OfflineTranscriptionState.Cancelled => "Przygotowanie napisów anulowane.",
            OfflineTranscriptionState.Error => "Nie udało się przygotować napisów.",
            _ => string.Empty
        };
    }

    private void EmitStatus(bool force)
    {
        var now = Environment.TickCount64;
        if (!force && now - Interlocked.Read(ref _lastStatusAt) < 200) return;
        Interlocked.Exchange(ref _lastStatusAt, now);

        OfflineTranscriptionStatus status;
        lock (_sync) status = _status;
        try
        {
            StatusChanged?.Invoke(this, status);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Transkrypcja wstępna: błąd subskrybenta statusu: {ex.Message}");
        }
    }

    private static void Validate(OfflineTranscriptionOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.MediaPath) || !File.Exists(options.MediaPath))
        {
            throw new InvalidOperationException("Brak materiału do transkrypcji.");
        }

        if (!File.Exists(options.FfmpegPath))
        {
            throw new InvalidOperationException("Brak ffmpeg do odczytu audio.");
        }

        if (!File.Exists(options.WorkerPath))
        {
            throw new InvalidOperationException("Brak silnika whisper.cpp (runtime\\whisper\\lumen-whisper.exe).");
        }

        if (!File.Exists(options.ModelPath))
        {
            throw new InvalidOperationException($"Brak modelu whisper: {options.ModelPath}.");
        }

        if (string.IsNullOrWhiteSpace(options.OutputPath))
        {
            throw new InvalidOperationException("Nie wskazano pliku napisów.");
        }
    }

    private static void TryDeleteOutput(string path)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Plik można usunąć później.
        }
    }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return ValueTask.CompletedTask;
        Cancel();
        return ValueTask.CompletedTask;
    }
}
