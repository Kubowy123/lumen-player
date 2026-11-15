using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using LumenPlayer.Core.Services;

namespace LumenPlayer.Engine.Mpv;

public sealed record MpvIpcEvent(
    string Name,
    long? Id,
    string? PropertyName,
    JsonElement? Data);

public sealed class MpvIpcClient : IAsyncDisposable
{
    private readonly string _pipeName;
    private readonly IAppLogger _logger;
    private readonly NamedPipeClientStream _pipe;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonElement?>> _pending = new();
    private StreamReader? _reader;
    private StreamWriter? _writer;
    private CancellationTokenSource? _cts;
    private Task? _readTask;
    private long _requestId;
    private int _disconnectRaised;
    private bool _disposed;

    public MpvIpcClient(string pipeName, IAppLogger logger)
    {
        _pipeName = pipeName;
        _logger = logger;
        _pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
    }

    public event EventHandler<MpvIpcEvent>? EventReceived;
    public event EventHandler<Exception?>? Disconnected;

    public bool IsConnected => _pipe.IsConnected && !_disposed;

    public async Task ConnectAsync(TimeSpan timeout, Func<bool>? isProcessAlive, CancellationToken cancellationToken = default)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await _pipe.ConnectAsync(250, cancellationToken).ConfigureAwait(false);
                break;
            }
            catch (TimeoutException)
            {
                if (DateTime.UtcNow >= deadline)
                {
                    throw new TimeoutException($"Nie udało się połączyć z mpv przez IPC w ciągu {timeout.TotalSeconds:0} s.");
                }

                if (isProcessAlive is not null && !isProcessAlive())
                {
                    throw new MpvProcessExitedException("Proces mpv zakończył się przed ustanowieniem połączenia IPC.", null);
                }
            }
        }

        _reader = new StreamReader(_pipe, new UTF8Encoding(false), false, 65536, leaveOpen: true);
        _writer = new StreamWriter(_pipe, new UTF8Encoding(false), 65536, leaveOpen: true)
        {
            AutoFlush = true,
            NewLine = "\n"
        };
        _cts = new CancellationTokenSource();
        _readTask = Task.Run(() => ReadLoopAsync(_cts.Token), _cts.Token);
        _logger.Info("Połączono z mpv przez IPC.");
    }

    public Task<JsonElement?> CommandAsync(params object[] command)
        => CommandAsync(TimeSpan.FromSeconds(15), CancellationToken.None, command);

    public async Task<JsonElement?> CommandAsync(TimeSpan timeout, CancellationToken cancellationToken, params object[] command)
    {
        if (_writer is null || _disposed)
        {
            throw new MpvException("Połączenie IPC z mpv nie jest aktywne.");
        }

        var id = Interlocked.Increment(ref _requestId);
        var tcs = new TaskCompletionSource<JsonElement?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = tcs;

        var payload = JsonSerializer.Serialize(new
        {
            command,
            request_id = id
        });

        try
        {
            await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await _writer.WriteLineAsync(payload.AsMemory(), cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _writeLock.Release();
            }

            return await tcs.Task.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            _pending.TryRemove(id, out _);
            throw new TimeoutException($"mpv nie odpowiedział na polecenie '{string.Join(" ", command)}'.");
        }
        catch
        {
            _pending.TryRemove(id, out _);
            throw;
        }
    }

    public async Task<JsonElement?> GetPropertyAsync(string name, CancellationToken cancellationToken = default)
    {
        try
        {
            return await CommandAsync(TimeSpan.FromSeconds(10), cancellationToken, "get_property", name)
                .ConfigureAwait(false);
        }
        catch (MpvCommandException ex) when (ex.Error is "property unavailable" or "property not found" or "error getting property")
        {
            return null;
        }
    }

    public Task SetPropertyAsync(string name, object value, CancellationToken cancellationToken = default)
        => CommandAsync(TimeSpan.FromSeconds(10), cancellationToken, "set_property", name, value);

    public Task ObservePropertyAsync(long id, string name)
        => CommandAsync("observe_property", id, name);

    public Task RequestLogMessagesAsync(string level)
        => CommandAsync("request_log_messages", level);

    private async Task ReadLoopAsync(CancellationToken cancellationToken)
    {
        Exception? failure = null;
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var line = await _reader!.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                if (line is null)
                {
                    break;
                }

                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                JsonDocument document;
                try
                {
                    document = JsonDocument.Parse(line);
                }
                catch (JsonException ex)
                {
                    _logger.Warn($"Nieprawidłowa wiadomość IPC mpv: {ex.Message}");
                    continue;
                }

                using (document)
                {
                    HandleMessage(document.RootElement);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // normalne zamknięcie
        }
        catch (Exception ex)
        {
            failure = ex;
            if (!_disposed)
            {
                _logger.Error("Pętla odbioru IPC mpv zakończyła się błędem.", ex);
            }
        }
        finally
        {
            if (!_disposed)
            {
                SignalDisconnected(failure);
            }
        }
    }

    private void HandleMessage(JsonElement root)
    {
        if (root.TryGetProperty("request_id", out var requestIdElement) &&
            requestIdElement.TryGetInt64(out var requestId))
        {
            if (!_pending.TryRemove(requestId, out var tcs))
            {
                return;
            }

            var error = root.TryGetProperty("error", out var errorElement)
                ? errorElement.GetString() ?? "unknown error"
                : "unknown error";
            if (!string.Equals(error, "success", StringComparison.Ordinal))
            {
                var command = root.TryGetProperty("command", out var commandElement)
                    ? commandElement.ToString()
                    : requestId.ToString(System.Globalization.CultureInfo.InvariantCulture);
                tcs.TrySetException(new MpvCommandException(command, error));
                return;
            }

            tcs.TrySetResult(root.TryGetProperty("data", out var responseData) ? responseData.Clone() : null);
            return;
        }

        if (!root.TryGetProperty("event", out var eventElement))
        {
            return;
        }

        var eventName = eventElement.GetString();
        if (string.IsNullOrWhiteSpace(eventName))
        {
            return;
        }

        long? id = root.TryGetProperty("id", out var idElement) && idElement.TryGetInt64(out var parsedId)
            ? parsedId
            : null;
        var propertyName = root.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;
        JsonElement? data = root.TryGetProperty("data", out var payload) ? payload.Clone() : null;

        // mpv umieszcza „reason”/„error” zdarzenia end-file na najwyższym poziomie
        // obiektu zdarzenia (bez zagnieżdżonego „data”).
        if (string.Equals(eventName, "end-file", StringComparison.Ordinal))
        {
            data = root.Clone();
        }

        try
        {
            EventReceived?.Invoke(this, new MpvIpcEvent(eventName, id, propertyName, data));
        }
        catch (Exception ex)
        {
            _logger.Error($"Wyjątek w obsłudze zdarzenia mpv '{eventName}'.", ex);
        }
    }

    private void SignalDisconnected(Exception? exception)
    {
        if (Interlocked.Exchange(ref _disconnectRaised, 1) != 0)
        {
            return;
        }

        foreach (var (_, tcs) in _pending)
        {
            tcs.TrySetException(new MpvException("Połączenie z mpv zostało przerwane.", exception ?? new IOException("IPC closed")));
        }
        _pending.Clear();

        try
        {
            Disconnected?.Invoke(this, exception);
        }
        catch (Exception ex)
        {
            _logger.Error("Wyjątek w obsłudze rozłączenia mpv.", ex);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cts?.Cancel();
        try
        {
            _writer?.Flush();
        }
        catch
        {
            // ignore
        }

        try
        {
            _pipe.Dispose();
        }
        catch
        {
            // ignore
        }

        if (_readTask is not null)
        {
            try
            {
                await _readTask.ConfigureAwait(false);
            }
            catch
            {
                // ignore
            }
        }

        try { _reader?.Dispose(); } catch { /* ignore */ }
        try { _writer?.Dispose(); } catch { /* ignore */ }
        _cts?.Dispose();
        _writeLock.Dispose();
    }
}
