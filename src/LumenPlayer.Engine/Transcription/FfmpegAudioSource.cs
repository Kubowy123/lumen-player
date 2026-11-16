using System.Diagnostics;
using System.Globalization;
using System.Text;
using LumenPlayer.Core.Services;

namespace LumenPlayer.Engine.Transcription;

/// <summary>
/// Dekoduje pojedynczą ścieżkę audio wybranego materiału do strumienia
/// 16 kHz mono PCM (s16le) za pomocą ffmpeg. Proces jest niezależny od mpv,
/// a czas próbek odpowiada osi czasu pliku (start = pozycja seek).
/// </summary>
public sealed class FfmpegAudioSource : IAsyncDisposable
{
    public const int SampleRate = 16000;
    public const int BytesPerSample = 2;

    private readonly Process _process;
    private readonly Stream _stdout;
    private readonly IAppLogger _logger;
    private readonly StringBuilder _stderr;
    private readonly object _stderrSync;
    private int _disposed;

    private FfmpegAudioSource(
        Process process,
        IAppLogger logger,
        double startPosition,
        StringBuilder stderr,
        object stderrSync)
    {
        _process = process;
        _stdout = process.StandardOutput.BaseStream;
        _logger = logger;
        _stderr = stderr;
        _stderrSync = stderrSync;
        StartPosition = startPosition;
    }

    public double StartPosition { get; }
    public bool HasExited => _process.HasExited;
    public int? ExitCode => _process.HasExited ? _process.ExitCode : null;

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

    public static IReadOnlyList<string> BuildArguments(string mediaPath, int streamIndex, int audioOrdinal, double startPosition)
    {
        var position = Math.Max(0, startPosition).ToString("0.###", CultureInfo.InvariantCulture);
        var map = streamIndex >= 0 ? $"0:{streamIndex}" : $"0:a:{Math.Max(0, audioOrdinal)}";
        return
        [
            "-hide_banner",
            "-nostdin",
            "-loglevel", "error",
            "-threads", "1",
            "-ss", position,
            "-i", mediaPath,
            "-map", map,
            "-vn", "-sn", "-dn",
            "-ac", "1",
            "-ar", SampleRate.ToString(CultureInfo.InvariantCulture),
            "-f", "s16le",
            "-"
        ];
    }

    public static FfmpegAudioSource Start(
        string ffmpegPath,
        string mediaPath,
        int streamIndex,
        int audioOrdinal,
        double startPosition,
        IAppLogger logger)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach (var argument in BuildArguments(mediaPath, streamIndex, audioOrdinal, startPosition))
        {
            startInfo.ArgumentList.Add(argument);
        }

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        if (!process.Start())
        {
            process.Dispose();
            throw new InvalidOperationException("Nie można uruchomić ffmpeg.");
        }

        try
        {
            process.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch
        {
            // Priorytet nie jest krytyczny.
        }

        var stderr = new StringBuilder();
        var stderrSync = new object();
        process.ErrorDataReceived += (_, args) =>
        {
            if (args.Data is null) return;
            lock (stderrSync)
            {
                stderr.AppendLine(args.Data);
            }
        };
        process.BeginErrorReadLine();

        logger.Info($"ffmpeg: dekodowanie audio od {startPosition:0.###} s (map {streamIndex} / a:{audioOrdinal}).");
        return new FfmpegAudioSource(process, logger, startPosition, stderr, stderrSync);
    }

    public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
        _stdout.ReadAsync(buffer, cancellationToken);

    public async Task<bool> WaitForExitAsync(TimeSpan timeout)
    {
        if (_process.HasExited) return true;
        using var cts = new CancellationTokenSource(timeout);
        try
        {
            await _process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return _process.HasExited;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

        try
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                try
                {
                    await _process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // Proces i tak zostanie zwolniony przez Dispose.
                }
            }
        }
        catch
        {
            // Zamknięcie nie może rzucać.
        }
        finally
        {
            try
            {
                _stdout.Dispose();
            }
            catch
            {
                // ignore
            }

            _process.Dispose();
        }
    }
}
