using LumenPlayer.Core.Services;

namespace LumenPlayer.Core.Models;

public sealed class MediaInfo
{
    public string FilePath { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string? FileFormat { get; init; }
    public double Duration { get; init; }
    public long? FileSize { get; init; }
    public int? VideoWidth { get; init; }
    public int? VideoHeight { get; init; }
    public double? Fps { get; init; }
    public string? VideoCodec { get; init; }
    public long? VideoBitrate { get; init; }
    public string? AudioCodec { get; init; }
    public long? AudioBitrate { get; init; }
    public string? HardwareDecoder { get; init; }
    public int ChapterCount { get; init; }
    public IReadOnlyList<MediaTrackInfo> Tracks { get; init; } = [];
    public IReadOnlyDictionary<string, string> Metadata { get; init; } = new Dictionary<string, string>();

    public string FileName => Path.GetFileName(FilePath);

    public string DurationDisplay => TimeFormatter.FormatDuration(Duration);
    public string FileSizeDisplay => TimeFormatter.FormatFileSize(FileSize);
    public string ResolutionDisplay => VideoWidth is > 0 && VideoHeight is > 0
        ? $"{VideoWidth} × {VideoHeight}"
        : "—";
    public string FpsDisplay => Fps is > 0 ? $"{Fps:0.###} fps" : "—";
    public string VideoBitrateDisplay => VideoBitrate is > 0 ? $"{VideoBitrate / 1000.0:0} kb/s" : "—";
    public string AudioBitrateDisplay => AudioBitrate is > 0 ? $"{AudioBitrate / 1000.0:0} kb/s" : "—";
    public string VideoCodecDisplay => string.IsNullOrWhiteSpace(VideoCodec) ? "—" : VideoCodec!;
    public string AudioCodecDisplay => string.IsNullOrWhiteSpace(AudioCodec) ? "—" : AudioCodec!;
    public string FileFormatDisplay => string.IsNullOrWhiteSpace(FileFormat) ? "—" : FileFormat!.ToUpperInvariant();
    public string HardwareDecoderDisplay => string.IsNullOrWhiteSpace(HardwareDecoder) || HardwareDecoder == "no"
        ? "programowe"
        : HardwareDecoder!;

    public int AudioTrackCount => Tracks.Count(t => t.Kind == TrackKind.Audio);
    public int SubtitleTrackCount => Tracks.Count(t => t.Kind == TrackKind.Subtitle);
    public bool HasVideo => Tracks.Any(t => t.Kind == TrackKind.Video && !t.IsImage);
}
