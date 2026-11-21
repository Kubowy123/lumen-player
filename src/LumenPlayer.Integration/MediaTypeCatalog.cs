namespace LumenPlayer.Integration;

public enum MediaKind
{
    Video,
    Audio
}

public sealed record MediaType(string Extension, string ProgId, string FriendlyName, MediaKind Kind);

/// <summary>
/// Pliki, które instalator rejestruje jako obsługiwane przez Lumen Player.
/// ProgID ma postać <c>LumenPlayer.mp4</c>, dzięki czemu nie koliduje z innymi odtwarzaczami.
/// </summary>
public static class MediaTypeCatalog
{
    public static IReadOnlyList<MediaType> All { get; } =
    [
        Video(".mp4", "Film MP4"),
        Video(".m4v", "Film M4V"),
        Video(".mov", "Film QuickTime"),
        Video(".mkv", "Film Matroska"),
        Video(".webm", "Film WebM"),
        Video(".avi", "Film AVI"),
        Video(".wmv", "Film Windows Media"),
        Video(".flv", "Film Flash"),
        Video(".f4v", "Film Flash MP4"),
        Video(".ts", "Strumień MPEG-TS"),
        Video(".m2ts", "Film Blu-ray (M2TS)"),
        Video(".mts", "Film AVCHD (MTS)"),
        Video(".mpg", "Film MPEG"),
        Video(".mpeg", "Film MPEG"),
        Video(".ogv", "Film Ogg"),
        Video(".3gp", "Film 3GPP"),
        Video(".3g2", "Film 3GPP2"),
        Video(".vob", "Film DVD (VOB)"),
        Video(".divx", "Film DivX"),
        Video(".asf", "Film ASF"),
        Audio(".mp3", "Plik MP3"),
        Audio(".flac", "Plik FLAC"),
        Audio(".m4a", "Plik M4A"),
        Audio(".aac", "Plik AAC"),
        Audio(".ogg", "Plik Ogg"),
        Audio(".oga", "Plik Ogg Audio"),
        Audio(".opus", "Plik Opus"),
        Audio(".wav", "Plik WAV"),
        Audio(".wma", "Plik Windows Media Audio"),
        Audio(".ape", "Plik Monkey's Audio"),
        Audio(".tak", "Plik TAK"),
        Audio(".wv", "Plik WavPack"),
        Audio(".mka", "Plik Matroska Audio"),
        Audio(".ac3", "Plik AC-3"),
        Audio(".dts", "Plik DTS"),
        Audio(".aiff", "Plik AIFF"),
        Audio(".aif", "Plik AIFF")
    ];

    public static string ProgramIdFor(string extension) => "LumenPlayer" + extension;

    public static string PerceivedType(MediaType type) => type.Kind == MediaKind.Video ? "video" : "music";

    private static MediaType Video(string extension, string friendlyName) =>
        new(extension, ProgramIdFor(extension), friendlyName, MediaKind.Video);

    private static MediaType Audio(string extension, string friendlyName) =>
        new(extension, ProgramIdFor(extension), friendlyName, MediaKind.Audio);
}
