using LumenPlayer.Core.Helpers;
using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;

namespace LumenPlayer.App.ViewModels;

public enum SubtitleOptionKind
{
    None,
    Embedded,
    ExternalTrack,
    ExternalFile
}

public sealed class SubtitleOptionViewModel
{
    public SubtitleOptionViewModel(
        SubtitleOptionKind kind,
        int trackId,
        string label,
        string? detail = null,
        string? filePath = null)
    {
        Kind = kind;
        TrackId = trackId;
        Label = label;
        Detail = detail ?? string.Empty;
        FilePath = filePath;
    }

    public SubtitleOptionKind Kind { get; }
    public int TrackId { get; }
    public string Label { get; }
    public string Detail { get; }
    public string? FilePath { get; }

    public string Display
    {
        get
        {
            var label = LumenPlayer.Core.Localization.LocalizationService.Instance.T(Label);
            var detail = LumenPlayer.Core.Localization.LocalizationService.Instance.T(Detail);
            return string.IsNullOrWhiteSpace(detail) ? label : $"{label} · {detail}";
        }
    }

    public override string ToString() => Display;

    public static SubtitleOptionViewModel None() =>
        new(SubtitleOptionKind.None, 0, "Brak napisów", "napisy wyłączone");

    public static SubtitleOptionViewModel FromTrack(MediaTrackInfo track) => new(
        track.IsExternal ? SubtitleOptionKind.ExternalTrack : SubtitleOptionKind.Embedded,
        track.Id,
        track.DisplayTitle,
        string.Join(" · ", new[]
        {
            string.IsNullOrWhiteSpace(track.Language) ? null : track.Language!.ToUpperInvariant(),
            track.Codec,
            track.IsExternal ? "zewnętrzne" : "wbudowane"
        }.Where(part => !string.IsNullOrWhiteSpace(part))));

    /// <summary>Ścieżka napisów generowanych na żywo przez Live Transcription.</summary>
    public static SubtitleOptionViewModel FromLiveTrack(MediaTrackInfo track) => new(
        SubtitleOptionKind.ExternalTrack,
        track.Id,
        "Live Transcription",
        string.Join(" · ", new[]
        {
            "transkrypcja na żywo",
            track.Codec
        }.Where(part => !string.IsNullOrWhiteSpace(part))));

    public static SubtitleOptionViewModel FromCandidate(ExternalSubtitleCandidate candidate) => new(
        SubtitleOptionKind.ExternalFile,
        0,
        System.IO.Path.GetFileNameWithoutExtension(candidate.Path),
        candidate.Language is null ? "plik zewnętrzny" : $"plik zewnętrzny · {candidate.Language}",
        candidate.Path);
}

