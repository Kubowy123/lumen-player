namespace LumenPlayer.Core.Models;

public sealed record ShortcutActionDefinition(
    string Id,
    string Category,
    string DisplayName,
    string DefaultGesture);

public static class ShortcutActions
{
    public const string OpenFile = "open_file";
    public const string PlayPause = "play_pause";
    public const string Stop = "stop";
    public const string Next = "next";
    public const string Previous = "previous";
    public const string SeekForward = "seek_forward";
    public const string SeekBack = "seek_back";
    public const string SeekForwardLong = "seek_forward_long";
    public const string SeekBackLong = "seek_back_long";
    public const string VolumeUp = "volume_up";
    public const string VolumeDown = "volume_down";
    public const string Mute = "mute";
    public const string Fullscreen = "fullscreen";
    public const string MiniPlayer = "mini_player";
    public const string AlwaysOnTop = "always_on_top";
    public const string Screenshot = "screenshot";
    public const string FrameNext = "frame_next";
    public const string FrameBack = "frame_back";
    public const string SpeedUp = "speed_up";
    public const string SpeedDown = "speed_down";
    public const string SpeedReset = "speed_reset";
    public const string ZoomIn = "zoom_in";
    public const string ZoomOut = "zoom_out";
    public const string ZoomReset = "zoom_reset";
    public const string ToggleSidebar = "toggle_sidebar";
    public const string ToggleSubtitles = "toggle_subtitles";
    public const string AbLoopA = "ab_loop_a";
    public const string AbLoopB = "ab_loop_b";
    public const string AbLoopClear = "ab_loop_clear";
    public const string OpenSettings = "open_settings";

    public static IReadOnlyList<ShortcutActionDefinition> All { get; } =
    [
        new(OpenFile, "Pliki", "Otwórz plik", "Ctrl+O"),
        new(PlayPause, "Odtwarzanie", "Odtwórz / pauza", "Space"),
        new(Stop, "Odtwarzanie", "Zatrzymaj", "Ctrl+OemPeriod"),
        new(Next, "Odtwarzanie", "Następny plik", "Ctrl+Right"),
        new(Previous, "Odtwarzanie", "Poprzedni plik", "Ctrl+Left"),
        new(SeekForward, "Odtwarzanie", "Przewiń +5 s", "Right"),
        new(SeekBack, "Odtwarzanie", "Przewiń -5 s", "Left"),
        new(SeekForwardLong, "Odtwarzanie", "Przewiń +30 s", "Shift+Right"),
        new(SeekBackLong, "Odtwarzanie", "Przewiń -30 s", "Shift+Left"),
        new(VolumeUp, "Dźwięk", "Głośniej", "Up"),
        new(VolumeDown, "Dźwięk", "Ciszej", "Down"),
        new(Mute, "Dźwięk", "Wycisz", "M"),
        new(SpeedUp, "Dźwięk", "Szybciej", "OemCloseBrackets"),
        new(SpeedDown, "Dźwięk", "Wolniej", "OemOpenBrackets"),
        new(SpeedReset, "Dźwięk", "Prędkość 1×", "Ctrl+Shift+R"),
        new(FrameNext, "Obraz", "Następna klatka", "OemPeriod"),
        new(FrameBack, "Obraz", "Poprzednia klatka", "OemComma"),
        new(Screenshot, "Obraz", "Zrzut ekranu", "F12"),
        new(ZoomIn, "Obraz", "Powiększ", "Ctrl+OemPlus"),
        new(ZoomOut, "Obraz", "Pomniejsz", "Ctrl+OemMinus"),
        new(ZoomReset, "Obraz", "Reset zoomu", "Ctrl+0"),
        new(Fullscreen, "Interfejs", "Pełny ekran", "F11"),
        new(MiniPlayer, "Interfejs", "Mini player", "Ctrl+M"),
        new(AlwaysOnTop, "Interfejs", "Zawsze na wierzchu", "Ctrl+T"),
        new(ToggleSidebar, "Interfejs", "Pokaż / ukryj panel boczny", "Ctrl+B"),
        new(ToggleSubtitles, "Napisy", "Włącz / wyłącz napisy", "V"),
        new(AbLoopA, "Odtwarzanie", "Ustaw punkt A", "A"),
        new(AbLoopB, "Odtwarzanie", "Ustaw punkt B", "B"),
        new(AbLoopClear, "Odtwarzanie", "Wyczyść pętlę A-B", "C"),
        new(OpenSettings, "Interfejs", "Ustawienia", "Ctrl+OemComma")
    ];

    public static IReadOnlyDictionary<string, ShortcutActionDefinition> ById { get; } =
        All.ToDictionary(a => a.Id, StringComparer.Ordinal);

    public static Dictionary<string, string> CreateDefaults() =>
        All.ToDictionary(a => a.Id, a => a.DefaultGesture, StringComparer.Ordinal);
}
