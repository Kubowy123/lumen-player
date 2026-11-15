using LumenPlayer.Core.Services;

namespace LumenPlayer.Core.Models;

public sealed class HistoryEntry
{
    public string Path { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public double Position { get; init; }
    public double Duration { get; init; }
    public DateTime LastPlayedUtc { get; init; }
    public int PlayCount { get; init; }

    public string FileName => System.IO.Path.GetFileName(Path);
    public string LastPlayedDisplay => TimeFormatter.FormatRelativeDate(LastPlayedUtc.ToLocalTime());
    public string PositionDisplay => TimeFormatter.FormatPosition(Position);
    public string DurationDisplay => Duration > 0 ? TimeFormatter.FormatDuration(Duration) : "—";
    public double ProgressPercent => Duration > 0 ? Math.Clamp(Position / Duration * 100.0, 0, 100) : 0;
    public bool CanResume => Position > 3 && (Duration <= 0 || Position < Duration - 5);
    public int PlayCountDisplay => PlayCount;
}
