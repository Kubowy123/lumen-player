using System.Diagnostics;
using System.Text;
using LumenPlayer.Core.Services;

namespace LumenPlayer.Engine.Mpv;

public sealed class MpvProcess : IDisposable
{
    private readonly Process _process;
    private readonly IAppLogger _logger;
    private readonly StringBuilder _stderr = new();
    private readonly object _stderrSync = new();
    private readonly List<string> _stderrTail = [];
    private int _disposed;

    private MpvProcess(Process process, IAppLogger logger, string logFile)
    {
        _process = process;
        _logger = logger;
        LogFile = logFile;
        _process.EnableRaisingEvents = true;
        _process.Exited += (_, _) =>
        {
            if (_disposed == 0)
            {
                logger.Warn($"Proces mpv zakończył działanie (kod {SafeExitCode()}).");
                Exited?.Invoke(this, EventArgs.Empty);
            }
        };
    }

    public event EventHandler? Exited;

    public int ProcessId => _process.Id;
    public bool HasExited => _process.HasExited;
    public string LogFile { get; }
    public int? ExitCode => _process.HasExited ? SafeExitCode() : null;

    public string StderrTail
    {
        get
        {
            lock (_stderrSync)
            {
                return string.Join(Environment.NewLine, _stderrTail);
            }
        }
    }

    public static MpvProcess Start(MpvProcessOptions options, string pipePath, IAppLogger logger)
    {
        if (!File.Exists(options.MpvPath))
        {
            throw new MpvNotFoundException($"Nie znaleziono pliku mpv.exe: {options.MpvPath}");
        }

        Directory.CreateDirectory(options.LogDirectory);
        var logFile = string.IsNullOrWhiteSpace(options.LogFile)
            ? Path.Combine(options.LogDirectory, $"mpv-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.log")
            : options.LogFile;

        var startInfo = new ProcessStartInfo
        {
            FileName = options.MpvPath,
            WorkingDirectory = Path.GetDirectoryName(options.MpvPath) ?? AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        foreach (var argument in BuildArguments(options, pipePath, logFile))
        {
            startInfo.ArgumentList.Add(argument);
        }

        logger.Info($"Uruchamianie mpv: {options.MpvPath}");
        var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
            {
                throw new MpvException("Nie udało się uruchomić procesu mpv.");
            }
        }
        catch (Exception ex) when (ex is not MpvException)
        {
            throw new MpvException($"Nie można uruchomić mpv.exe: {ex.Message}", ex);
        }

        var result = new MpvProcess(process, logger, logFile);
        result.StartPump(process.StandardError);
        result.StartPump(process.StandardOutput);
        return result;
    }

    private static IEnumerable<string> BuildArguments(MpvProcessOptions options, string pipePath, string logFile)
    {
        yield return "--no-config";
        yield return "--load-scripts=no";
        yield return "--idle=yes";
        yield return "--keep-open=no";
        yield return "--force-window=no";
        yield return "--input-ipc-server=" + pipePath;
        yield return "--input-default-bindings=no";
        yield return "--input-vo-keyboard=no";
        yield return "--input-terminal=no";
        yield return "--input-cursor=no";
        yield return "--focus-on=never";
        yield return "--window-dragging=no";
        yield return "--drag-and-drop=no";
        yield return "--cursor-autohide=no";
        yield return "--osc=no";
        yield return "--osd-bar=no";
        yield return "--osd-level=1";
        yield return "--osd-duration=1600";
        yield return "--osd-font=Segoe UI";
        yield return "--osd-font-size=34";
        yield return "--osd-color=#FFFFFFFF";
        yield return "--osd-border-color=#CC000000";
        yield return "--osd-border-size=2";
        yield return "--sub-auto=no";
        yield return "--audio-file-auto=no";
        yield return "--sub-font=Segoe UI";
        yield return "--sub-font-size=55";
        yield return "--sub-color=#FFFFFFFF";
        yield return "--sub-border-size=2.5";
        yield return "--sub-shadow-offset=0";
        // W trybie --wid (osadzenie w oknie WPF) napisy rysowane jako OSD
        // nie trafiają do okna potomnego mpv. Wtapianie w klatkę wideo to naprawia.
        yield return "--blend-subtitles=yes";
        yield return "--ytdl=no";
        yield return "--save-position-on-quit=no";
        yield return "--hr-seek=yes";
        yield return "--cache=yes";
        yield return "--cache-secs=" + options.CacheSeconds;
        yield return "--demuxer-max-bytes=268435456";
        yield return "--demuxer-max-back-bytes=67108864";
        yield return "--video-sync=audio";
        yield return "--volume-max=130";
        yield return "--volume=" + options.Volume.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        yield return "--mute=" + (options.Muted ? "yes" : "no");
        yield return "--speed=" + options.Speed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        yield return "--audio-pitch-correction=" + (options.PitchCorrection ? "yes" : "no");
        yield return "--screenshot-format=png";
        yield return "--screenshot-high-bit-depth=no";
        if (!string.IsNullOrWhiteSpace(options.ScreenshotDirectory))
        {
            yield return "--screenshot-directory=" + options.ScreenshotDirectory;
        }

        yield return "--audio-client-name=Lumen Player";
        yield return "--title=Lumen Player";
        yield return "--terminal=no";
        yield return "--msg-level=all=info";
        yield return "--log-file=" + logFile;

        if (options.Headless)
        {
            yield return "--vo=null";
            yield return "--ao=null";
            yield return "--hwdec=no";
            yield return "--no-video";
        }
        else
        {
            yield return "--vo=gpu";
            yield return "--hwdec=" + options.HardwareDecoding;
            if (options.VideoWindowHandle is { } handle && handle != IntPtr.Zero)
            {
                var value = unchecked((uint)handle.ToInt64());
                yield return "--wid=" + value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }
    }

    private void StartPump(StreamReader reader)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
                {
                    lock (_stderrSync)
                    {
                        _stderr.AppendLine(line);
                        _stderrTail.Add(line);
                        if (_stderrTail.Count > 120)
                        {
                            _stderrTail.RemoveAt(0);
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        _logger.Mpv("stderr", line);
                    }
                }
            }
            catch
            {
                // Proces zakończony — ignore.
            }
        });
    }

    public async Task<bool> WaitForExitAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeout);
            await _process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    public void Kill()
    {
        try
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // ignore
        }
    }

    private int SafeExitCode()
    {
        try
        {
            return _process.HasExited ? _process.ExitCode : -1;
        }
        catch
        {
            return -1;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        Kill();
        _process.Dispose();
    }
}
