using System.Text;

namespace LumenPlayer.Core.Services;

public interface IAppLogger
{
    string LogDirectory { get; }
    void Info(string message);
    void Warn(string message);
    void Error(string message, Exception? exception = null);
    void Mpv(string level, string text);
}

public sealed class FileLogger : IAppLogger, IDisposable
{
    private readonly object _sync = new();
    private readonly string _prefix;
    private StreamWriter? _writer;
    private DateTime _currentDate;
    private long _writtenBytes;
    private const long MaxBytesPerFile = 8 * 1024 * 1024;

    public FileLogger(string logDirectory, string prefix = "app")
    {
        LogDirectory = logDirectory;
        _prefix = prefix;
        Directory.CreateDirectory(logDirectory);
        EnsureWriter();
    }

    public string LogDirectory { get; }

    public void Info(string message) => Write("INFO", message);
    public void Warn(string message) => Write("WARN", message);

    public void Error(string message, Exception? exception = null)
    {
        var text = exception is null
            ? message
            : $"{message}{Environment.NewLine}{exception}";
        Write("ERROR", text);
    }

    public void Mpv(string level, string text)
    {
        var normalized = level.ToLowerInvariant() switch
        {
            "fatal" or "error" => "ERROR",
            "warn" => "WARN",
            "debug" or "trace" or "v" => "DEBUG",
            _ => "INFO"
        };
        Write($"MPV/{normalized}", text);
    }

    private void Write(string level, string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";
        lock (_sync)
        {
            try
            {
                EnsureWriter();
                _writer?.WriteLine(line);
                _writtenBytes += Encoding.UTF8.GetByteCount(line) + 2;
                if (_writtenBytes >= MaxBytesPerFile)
                {
                    Rotate();
                }
            }
            catch
            {
                // Logowanie nigdy nie może przerwać odtwarzania.
            }
        }
    }

    private void EnsureWriter()
    {
        if (DateTime.Today != _currentDate)
        {
            Rotate();
            return;
        }

        _writer ??= CreateWriter();
    }

    private StreamWriter CreateWriter()
    {
        _currentDate = DateTime.Today;
        var path = Path.Combine(LogDirectory, $"{_prefix}-{DateTime.Now:yyyyMMdd}.log");
        var exists = File.Exists(path);
        var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        _writtenBytes = stream.Length;
        if (exists && _writtenBytes > 0)
        {
            stream.WriteByte((byte)'\n');
        }

        return new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
    }

    private void Rotate()
    {
        try
        {
            _writer?.Dispose();
        }
        catch
        {
            // ignore
        }

        _writer = null;
        _writtenBytes = 0;
        _writer = CreateWriter();
        CleanupOldLogs();
    }

    private void CleanupOldLogs()
    {
        try
        {
            var files = Directory.GetFiles(LogDirectory, $"{_prefix}-*.log")
                .Select(path => new FileInfo(path))
                .OrderByDescending(info => info.CreationTimeUtc)
                .Skip(10)
                .ToList();

            foreach (var file in files)
            {
                file.Delete();
            }
        }
        catch
        {
            // ignore
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            _writer?.Dispose();
            _writer = null;
        }
    }
}
