using LumenPlayer.Core.Models;

namespace LumenPlayer.Engine.Mpv;

public sealed class MpvEngineOptions
{
    public required string MpvPath { get; init; }
    public required string LogDirectory { get; init; }
    public IntPtr VideoWindowHandle { get; init; }
    public bool Headless { get; init; }
    public string HardwareDecoding { get; init; } = "auto-safe";
    public double Volume { get; init; } = 100;
    public bool Muted { get; init; }
    public double Speed { get; init; } = 1.0;
    public bool PitchCorrection { get; init; } = true;
    public string ScreenshotDirectory { get; init; } = string.Empty;
    public int CacheSeconds { get; init; } = 30;
}

public sealed class MpvPropertyEventArgs : EventArgs
{
    public MpvPropertyEventArgs(string name, System.Text.Json.JsonElement? data)
    {
        Name = name;
        Data = data;
    }

    public string Name { get; }
    public System.Text.Json.JsonElement? Data { get; }
}

public sealed class MpvFileLoadedEventArgs : EventArgs
{
    public string? Path { get; init; }
    public IReadOnlyList<MediaTrackInfo> Tracks { get; init; } = [];
}

public sealed class MpvEndFileEventArgs : EventArgs
{
    public string? Reason { get; init; }
    public string? Error { get; init; }
    public string? Path { get; init; }
    public bool IsError => string.Equals(Reason, "error", StringComparison.OrdinalIgnoreCase);
    public bool IsEof => string.Equals(Reason, "eof", StringComparison.OrdinalIgnoreCase);
}

public sealed class MpvCrashedEventArgs : EventArgs
{
    public MpvCrashedEventArgs(string message, int? exitCode = null, Exception? exception = null)
    {
        Message = message;
        ExitCode = exitCode;
        Exception = exception;
    }

    public string Message { get; }
    public int? ExitCode { get; }
    public Exception? Exception { get; }
}
