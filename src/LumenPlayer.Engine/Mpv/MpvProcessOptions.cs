namespace LumenPlayer.Engine.Mpv;

public sealed class MpvProcessOptions
{
    public required string MpvPath { get; init; }
    public required string LogDirectory { get; init; }
    public IntPtr? VideoWindowHandle { get; init; }
    public bool Headless { get; init; }
    public string HardwareDecoding { get; init; } = "auto-safe";
    public double Volume { get; init; } = 100;
    public bool Muted { get; init; }
    public double Speed { get; init; } = 1.0;
    public bool PitchCorrection { get; init; } = true;
    public string ScreenshotDirectory { get; init; } = string.Empty;
    public int CacheSeconds { get; init; } = 30;
    public string LogFile { get; init; } = string.Empty;
}
