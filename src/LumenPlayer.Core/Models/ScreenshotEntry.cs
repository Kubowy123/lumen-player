using LumenPlayer.Core.Services;

namespace LumenPlayer.Core.Models;

public sealed class ScreenshotEntry
{
    public string FilePath { get; init; } = string.Empty;
    public string MediaPath { get; init; } = string.Empty;
    public string MediaTitle { get; init; } = string.Empty;
    public double PositionSeconds { get; init; }
    public DateTime CreatedUtc { get; init; }

    public string FileName => System.IO.Path.GetFileName(FilePath);
    public string CreatedDisplay => TimeFormatter.FormatRelativeDate(CreatedUtc.ToLocalTime());
    public string PositionDisplay => TimeFormatter.FormatTimestamp(PositionSeconds);
    public bool Exists => System.IO.File.Exists(FilePath);
}
