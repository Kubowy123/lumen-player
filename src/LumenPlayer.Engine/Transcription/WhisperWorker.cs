using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using LumenPlayer.Core.Services;

namespace LumenPlayer.Engine.Transcription;

public sealed class WhisperSegmentResult
{
    public required int StartMs { get; init; }
    public required int EndMs { get; init; }
    public required string Text { get; init; }
}

public sealed class WhisperResult
{
    public required IReadOnlyList<WhisperSegmentResult> Segments { get; init; }
    public required string Language { get; init; }
    public required long ElapsedMs { get; init; }
    public bool Skipped { get; init; }
}

public sealed class WhisperWorkerException : Exception
{
    public WhisperWorkerException(string message) : base(message) { }
    public WhisperWorkerException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>
/// Proces roboczy whisper.cpp (lumen-whisper.exe). Model wczytywany jest raz,
/// a kolejne okna audio trafiają przez strumień binarny stdin. Wyniki wracają
/// jako linie JSON na stdout. Dzięki osobnemu procesowi awaria silnika nie
/// zagraża odtwarzaczowi.
/// </summary>
public sealed class WhisperWorker : IAsyncDisposable
{
    private const int RequestTranscribe = 1;
    private const int RequestSetLanguage = 2;
    private const int RequestShutdown = 3;

    private readonly string _workerPath;
    private readonly string _modelPath;
    private readonly int _threads;
    private readonly string _language;
    private readonly ProcessPriorityClass _priority;
    private readonly IAppLogger _logger;
    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private readonly SemaphoreSlim _requestGate = new(1, 1);
    private readonly ConcurrentDictionary<long, TaskCompletionSource<WhisperResult>> _pending = new();
    private readonly StringBuilder _stderr = new();
    private readonly object _stderrSync = new();

    private Process? _process;
    private Stream? _stdin;
    private StreamReader? _stdout;
    private CancellationTokenSource? _readerCts;
    private Task? _readerTask;
    private long _nextId;
    private int _disposed;
    private int _failed;

    public WhisperWorker(
        string workerPath,
        string modelPath,
        string language,
        int threads,
        ProcessPriorityClass priority,
        IAppLogger logger)
    {
        _workerPath = workerPath;
        _modelPath = modelPath;
        _language = language;
        _threads = Math.Clamp(threads, 1, 16);
        _priority = priority;
        _logger = logger;
    }

    public event EventHandler<string>? Failed;

    public bool IsRunning => _process is { HasExited: false } && _stdout is not null;
    public string ModelPath => _modelPath;
    public string Language { get; private set; } = "auto";

    public string StderrTail
    {
        get
        {
            lock (_stderrSync)
            {
                var text = _stderr.ToString();
                return text.Length <= 4000 ? text : text[^4000..];
            }
        }
    }

    public static IReadOnlyList<string> BuildArguments(string modelPath, string language, int threads) =>
    [
        "--model", modelPath,
        "--threads", Math.Clamp(threads, 1, 16).ToString(System.Globalization.CultureInfo.InvariantCulture),
        "--language", string.IsNullOrWhiteSpace(language) ? "auto" : language
    ];

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_workerPath))
        {
            throw new WhisperWorkerException(
                $"Brak procesu roboczego whisper.cpp: {_workerPath}. Uruchom scripts/fetch-whisper.ps1.");
        }

        if (!File.Exists(_modelPath))
        {
            throw new WhisperWorkerException(
                $"Brak modelu whisper: {_modelPath}. Pobierz model w panelu Live Transcription.");
        }

        Language = string.IsNullOrWhiteSpace(_language) ? "auto" : _language;

        var startInfo = new ProcessStartInfo
        {
            FileName = _workerPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = Path.GetDirectoryName(_workerPath) ?? AppContext.BaseDirectory
        };

        foreach (var argument in BuildArguments(_modelPath, Language, _threads))
        {
            startInfo.ArgumentList.Add(argument);
        }

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        if (!process.Start())
        {
            process.Dispose();
            throw new WhisperWorkerException("Nie można uruchomić procesu whisper.cpp.");
        }

        try
        {
            process.PriorityClass = _priority;
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie można ustawić priorytetu whisper ({_priority}): {ex.Message}");
        }

        _process = process;
        _stdin = process.StandardInput.BaseStream;
        _stdout = process.StandardOutput;
        process.ErrorDataReceived += OnStderr;
        process.BeginErrorReadLine();
        process.Exited += OnExited;

        var ready = await WaitForReadyAsync(cancellationToken).ConfigureAwait(false);
        _readerCts = new CancellationTokenSource();
        _readerTask = Task.Run(() => ReadLoopAsync(_readerCts.Token), CancellationToken.None);
        _logger.Info($"whisper.cpp gotowy ({ready}, wątki: {_threads}, priorytet: {_priority}).");
    }

    public async Task<WhisperResult> TranscribeAsync(short[] samples, CancellationToken cancellationToken)
    {
        if (_process is null || _stdin is null)
        {
            throw new WhisperWorkerException("Proces whisper nie jest uruchomiony.");
        }

        await _requestGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var id = Interlocked.Increment(ref _nextId);
            var completion = new TaskCompletionSource<WhisperResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending[id] = completion;
            try
            {
                await WriteAsync(RequestTranscribe, id, samples.Length, -1, samples, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch
            {
                _pending.TryRemove(id, out _);
                throw;
            }

            return await completion.Task.ConfigureAwait(false);
        }
        finally
        {
            _requestGate.Release();
        }
    }

    public async Task SetLanguageAsync(string language, CancellationToken cancellationToken)
    {
        Language = string.IsNullOrWhiteSpace(language) ? "auto" : language;
        var code = Encoding.UTF8.GetBytes(Language);
        var header = new byte[24];
        BinaryPrimitives.WriteInt32LittleEndian(header, RequestSetLanguage);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4), 0);
        BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(8), 0);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(16), code.Length);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(20), -1);

        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var stdin = _stdin ?? throw new WhisperWorkerException("Strumień whisper został zamknięty.");
            await stdin.WriteAsync(header, cancellationToken).ConfigureAwait(false);
            if (code.Length > 0)
            {
                await stdin.WriteAsync(code, cancellationToken).ConfigureAwait(false);
            }

            await stdin.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _writeGate.Release();
        }
    }

    private async Task WriteAsync(
        int type,
        long requestId,
        int sampleCount,
        int languageId,
        short[] samples,
        CancellationToken cancellationToken)
    {
        var header = new byte[24];
        BinaryPrimitives.WriteInt32LittleEndian(header, type);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4), 0);
        BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(8), requestId);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(16), sampleCount);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(20), languageId);

        await _writeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var stdin = _stdin ?? throw new WhisperWorkerException("Strumień whisper został zamknięty.");
            await stdin.WriteAsync(header, cancellationToken).ConfigureAwait(false);
            if (samples.Length > 0)
            {
                var bytes = new byte[samples.Length * sizeof(short)];
                Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
                await stdin.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
            }

            await stdin.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _writeGate.Release();
        }
    }

    private async Task<string> WaitForReadyAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(90));

        while (true)
        {
            string? line;
            try
            {
                line = await _stdout!.ReadLineAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new WhisperWorkerException(
                    "whisper.cpp nie zgłosił gotowości w ciągu 90 s. Sprawdź model i log aplikacji.");
            }

            if (line is null)
            {
                throw new WhisperWorkerException(
                    "whisper.cpp zakończył działanie podczas wczytywania modelu. " + StderrTail);
            }

            if (line.Length == 0) continue;
            try
            {
                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                var @event = root.TryGetProperty("event", out var eventProperty) ? eventProperty.GetString() : null;
                if (@event == "ready")
                {
                    return root.TryGetProperty("model", out var model) ? model.GetString() ?? _modelPath : _modelPath;
                }

                if (@event == "fatal")
                {
                    var message = root.TryGetProperty("message", out var messageProperty)
                        ? messageProperty.GetString()
                        : null;
                    throw new WhisperWorkerException(message ?? "Nie można wczytać modelu whisper.");
                }
            }
            catch (JsonException)
            {
                // Linia niebędąca zdarzeniem (np. komunikat biblioteki) — ignorujemy.
            }
        }
    }

    private async Task ReadLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested && _stdout is not null)
            {
                var line = await _stdout.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (line is null) break;
                if (line.Length == 0 || line[0] != '{') continue;
                HandleLine(line);
            }
        }
        catch (OperationCanceledException)
        {
            // normalne zamknięcie
        }
        catch (Exception ex)
        {
            RaiseFailure($"Błąd odczytu wyników whisper: {ex.Message}");
        }
        finally
        {
            CompletePending(new WhisperWorkerException("Proces whisper zakończył działanie."));
        }
    }

    private void HandleLine(string line)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(line);
        }
        catch (JsonException)
        {
            _logger.Warn($"whisper: nieprawidłowa linia JSON: {line[..Math.Min(200, line.Length)]}");
            return;
        }

        using (document)
        {
            var root = document.RootElement;
            var @event = root.TryGetProperty("event", out var eventProperty) ? eventProperty.GetString() : null;

            if (@event == "result" && root.TryGetProperty("id", out var idProperty) &&
                idProperty.TryGetInt64(out var id) && _pending.TryRemove(id, out var completion))
            {
                var segments = new List<WhisperSegmentResult>();
                if (root.TryGetProperty("segments", out var segmentsProperty) &&
                    segmentsProperty.ValueKind == JsonValueKind.Array)
                {
                    foreach (var segment in segmentsProperty.EnumerateArray())
                    {
                        var text = segment.TryGetProperty("text", out var textProperty)
                            ? textProperty.GetString() ?? string.Empty
                            : string.Empty;
                        segments.Add(new WhisperSegmentResult
                        {
                            StartMs = segment.TryGetProperty("t0", out var t0) && t0.TryGetInt32(out var start) ? start : 0,
                            EndMs = segment.TryGetProperty("t1", out var t1) && t1.TryGetInt32(out var end) ? end : 0,
                            Text = text
                        });
                    }
                }

                completion.TrySetResult(new WhisperResult
                {
                    Segments = segments,
                    Language = root.TryGetProperty("lang", out var language) ? language.GetString() ?? string.Empty : string.Empty,
                    ElapsedMs = root.TryGetProperty("elapsedMs", out var elapsed) && elapsed.TryGetInt64(out var ms) ? ms : 0,
                    Skipped = root.TryGetProperty("skipped", out var skipped) && skipped.ValueKind == JsonValueKind.True
                });
                return;
            }

            if (@event == "error")
            {
                var message = root.TryGetProperty("message", out var messageProperty)
                    ? messageProperty.GetString()
                    : null;
                _logger.Warn($"whisper: {message ?? "nieznany błąd"}");
                return;
            }

            if (@event == "fatal")
            {
                var message = root.TryGetProperty("message", out var messageProperty)
                    ? messageProperty.GetString()
                    : null;
                RaiseFailure(message ?? "Krytyczny błąd whisper.cpp.");
            }
        }
    }

    private void OnStderr(object? sender, DataReceivedEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(args.Data)) return;
        lock (_stderrSync)
        {
            _stderr.AppendLine(args.Data);
        }
    }

    private void OnExited(object? sender, EventArgs e)
    {
        if (_disposed != 0) return;
        RaiseFailure($"Proces whisper zakończył działanie (kod {_process?.ExitCode}). {StderrTail}");
    }

    private void RaiseFailure(string message)
    {
        if (Interlocked.Exchange(ref _failed, 1) != 0) return;
        _logger.Error($"whisper.cpp: {message}");
        CompletePending(new WhisperWorkerException(message));
        try
        {
            Failed?.Invoke(this, message);
        }
        catch
        {
            // Wyjątki subskrybentów nie mogą przerwać pracy silnika.
        }
    }

    private void CompletePending(Exception exception)
    {
        foreach (var key in _pending.Keys)
        {
            if (_pending.TryRemove(key, out var completion))
            {
                completion.TrySetException(exception);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

        try
        {
            if (_stdin is not null)
            {
                try
                {
                    var header = new byte[24];
                    BinaryPrimitives.WriteInt32LittleEndian(header, RequestShutdown);
                    await _stdin.WriteAsync(header).ConfigureAwait(false);
                    await _stdin.FlushAsync().ConfigureAwait(false);
                }
                catch
                {
                    // Proces mógł już zakończyć działanie.
                }
            }
        }
        catch
        {
            // ignore
        }

        try
        {
            _readerCts?.Cancel();
        }
        catch
        {
            // ignore
        }

        try
        {
            if (_process is { HasExited: false })
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                try
                {
                    await _process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    _process.Kill(entireProcessTree: true);
                }
            }
        }
        catch
        {
            // ignore
        }

        CompletePending(new OperationCanceledException("Transkrypcja została zatrzymana."));

        try
        {
            _stdin?.Dispose();
        }
        catch
        {
            // ignore
        }

        _stdout?.Dispose();
        _process?.Dispose();

        if (_readerTask is not null)
        {
            try
            {
                await _readerTask.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            }
            catch
            {
                // ignore
            }
        }

        _readerCts?.Dispose();
        _writeGate.Dispose();
        _requestGate.Dispose();
    }
}
