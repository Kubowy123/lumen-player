using LumenPlayer.Core.Localization;

namespace LumenPlayer.Core.Models;

public sealed class MediaTrackInfo
{
    public int Id { get; init; }
    public TrackKind Kind { get; init; }
    public string? Title { get; init; }
    public string? Language { get; init; }
    public string? Codec { get; init; }
    public string? CodecDescription { get; init; }
    public int? Channels { get; init; }
    public int? SampleRate { get; init; }
    public int? Width { get; init; }
    public int? Height { get; init; }
    public double? Fps { get; init; }
    public bool IsDefault { get; init; }
    public bool IsExternal { get; init; }
    public bool IsSelected { get; init; }
    public bool IsImage { get; init; }
    public bool IsCommentary { get; init; }
    public bool IsHearingImpaired { get; init; }

    /// <summary>
    /// Indeks strumienia w kontenerze według FFmpeg (mpv: „ff-index”).
    /// Różni się od identyfikatora ścieżki mpv — używany wyłącznie do mapowania ffmpeg.
    /// </summary>
    public int? FfIndex { get; init; }

    public string DisplayTitle
    {
        get
        {
            var name = !string.IsNullOrWhiteSpace(Title)
                ? Title!
                : !string.IsNullOrWhiteSpace(Language)
                    ? Language!.ToUpperInvariant()
                    : LocalizationService.Instance.F("Ścieżka {0}", Id);

            return IsCommentary
                ? LocalizationService.Instance.F("{0} (komentarz)", name)
                : name;
        }
    }

    public string LanguageDisplay => string.IsNullOrWhiteSpace(Language)
        ? LocalizationService.Instance.T("nieznany")
        : Language!;

    public string CodecDisplay => string.IsNullOrWhiteSpace(Codec)
        ? LocalizationService.Instance.T("nieznany")
        : string.IsNullOrWhiteSpace(CodecDescription) ? Codec! : $"{Codec} ({CodecDescription})";

    public string ChannelsDisplay => Channels switch
    {
        1 => "mono",
        2 => "stereo",
        6 => "5.1",
        8 => "7.1",
        null => "—",
        _ => LocalizationService.Instance.F("{0} kanałów", Channels)
    };

    public string ResolutionDisplay => Width is > 0 && Height is > 0 ? $"{Width}×{Height}" : "—";

    public string KindDisplay => Kind switch
    {
        TrackKind.Video => LocalizationService.Instance.T("Obraz"),
        TrackKind.Audio => LocalizationService.Instance.T("Dźwięk"),
        TrackKind.Subtitle => LocalizationService.Instance.T("Napisy"),
        _ => LocalizationService.Instance.T("Inne")
    };
}
