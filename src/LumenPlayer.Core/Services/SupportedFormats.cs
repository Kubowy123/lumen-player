namespace LumenPlayer.Core.Services;

public static class SupportedFormats
{
    public static readonly IReadOnlySet<string> VideoExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mkv", ".mov", ".avi", ".webm", ".wmv", ".m4v", ".mpg", ".mpeg",
        ".ts", ".m2ts", ".mts", ".flv", ".ogv", ".3gp", ".3g2", ".vob", ".divx",
        ".asf", ".f4v", ".rm", ".rmvb", ".mxf"
    };

    public static readonly IReadOnlySet<string> AudioExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".flac", ".wav", ".ogg", ".oga", ".aac", ".m4a", ".opus", ".wma",
        ".aiff", ".aif", ".ape", ".alac", ".mka", ".dsf", ".dff", ".ac3", ".dts",
        ".m4b", ".mp2"
    };

    public static readonly IReadOnlySet<string> SubtitleExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".srt", ".ass", ".ssa", ".vtt", ".sub", ".idx", ".smi", ".sami", ".rt", ".ttml", ".dfxp"
    };

    public static readonly IReadOnlySet<string> MediaExtensions = new HashSet<string>(
        VideoExtensions.Concat(AudioExtensions), StringComparer.OrdinalIgnoreCase);

    public static bool IsMediaFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        return MediaExtensions.Contains(Path.GetExtension(path));
    }

    public static bool IsSubtitleFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        return SubtitleExtensions.Contains(Path.GetExtension(path));
    }

    public static string MediaFilter =>
        "Pliki multimedialne|" + string.Join(";", MediaExtensions.Select(e => "*" + e)) +
        "|Wideo|" + string.Join(";", VideoExtensions.Select(e => "*" + e)) +
        "|Dźwięk|" + string.Join(";", AudioExtensions.Select(e => "*" + e)) +
        "|Wszystkie pliki|*.*";

    public static string SubtitleFilter =>
        "Napisy|" + string.Join(";", SubtitleExtensions.Select(e => "*" + e)) + "|Wszystkie pliki|*.*";

    public static string PlaylistFilter => "Playlisty|*.lumenplaylist;*.m3u;*.m3u8|Wszystkie pliki|*.*";
}
