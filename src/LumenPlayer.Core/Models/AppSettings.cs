using System.Text.Json.Serialization;

namespace LumenPlayer.Core.Models;

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 2;

    // Odtwarzanie
    public double Volume { get; set; } = 100;
    public bool Muted { get; set; }
    public double Speed { get; set; } = 1.0;
    public bool PitchCorrection { get; set; } = true;
    public double AudioDelaySeconds { get; set; }
    public HardwareDecodingMode HardwareDecoding { get; set; } = HardwareDecodingMode.AutoSafe;

    // Język interfejsu: "system", "pl" lub "en"
    public string UiLanguage { get; set; } = "system";

    // Zachowanie
    public bool ResumePlayback { get; set; } = true;
    public bool AutoLoadSubtitles { get; set; }
    public bool RememberAudioTracks { get; set; } = true;
    public bool AutoPlayNext { get; set; } = true;
    public bool AlwaysOnTop { get; set; }
    public bool ShowSidePanel { get; set; } = true;
    public SidePanelKind SelectedPanel { get; set; } = SidePanelKind.Playlist;
    public RepeatMode RepeatMode { get; set; } = RepeatMode.None;
    public bool Shuffle { get; set; }
    public bool MiniPlayer { get; set; }

    // Obraz
    public double VideoBrightness { get; set; }
    public double VideoContrast { get; set; }
    public double VideoSaturation { get; set; }
    public double VideoGamma { get; set; }
    public double VideoSharpen { get; set; }
    public double VideoZoomLog2 { get; set; }
    public string VideoAspectRatio { get; set; } = "auto";
    public bool Deinterlace { get; set; }

    // Napisy
    public double SubtitleFontSize { get; set; } = 55;
    public string SubtitleColor { get; set; } = "#FFFFFFFF";
    public double SubtitlePosition { get; set; } = 95;
    public int SubtitleDelayMs { get; set; }
    public bool SubtitlesVisible { get; set; }

    // Wygląd
    public string AppearanceTheme { get; set; } = "default";
    public string AccentColor { get; set; } = "#FFB454";
    public int AccentSoftPercent { get; set; } = 18;
    public double UiCornerRadius { get; set; } = 8;
    public bool ShowAbMarkers { get; set; } = true;
    public bool HighlightAbLoopRegion { get; set; } = true;

    // Czcionka interfejsu
    public string UiFontFamily { get; set; } = "Segoe UI";
    public double UiFontSize { get; set; } = 13;
    public bool UiFontBold { get; set; }
    public bool UiFontItalic { get; set; }
    public bool UiIconBold { get; set; }
    public bool UiIconItalic { get; set; }

    // Aktualizacje
    public bool AutoCheckForUpdates { get; set; } = true;

    // Wstępna transkrypcja całego materiału przed odtwarzaniem
    public bool PreTranscribeBeforePlayback { get; set; }

    // Live Transcription (whisper.cpp + ffmpeg)
    public bool LiveTranscriptionEnabled { get; set; }
    public string TranscriptionModel { get; set; } = "ggml-base.bin";
    public string TranscriptionModelDirectory { get; set; } = string.Empty;
    public string TranscriptionLanguage { get; set; } = "auto";
    public int TranscriptionAudioTrackId { get; set; }
    public int TranscriptionThreads { get; set; }
    public string TranscriptionPriority { get; set; } = "BelowNormal";
    public bool TranscriptionPartials { get; set; } = true;

    // Equalizer
    public bool EqEnabled { get; set; }
    public string EqPresetName { get; set; } = "Płaski";
    public double EqPreampDb { get; set; }
    public double[] EqGains { get; set; } = EqPresetLibrary.CreateFlatGains();
    public double[] EqFrequencies { get; set; } = EqPresetLibrary.DefaultFrequencies.ToArray();
    public List<EqPreset> CustomEqPresets { get; set; } = [];

    // Zrzuty ekranu
    public string ScreenshotDirectory { get; set; } = string.Empty;
    public bool ScreenshotWithSubtitles { get; set; } = true;

    // Okno
    public double WindowWidth { get; set; } = 1360;
    public double WindowHeight { get; set; } = 820;
    public double WindowLeft { get; set; } = double.NaN;
    public double WindowTop { get; set; } = double.NaN;
    public bool WindowMaximized { get; set; }
    public bool RestorePlaylistOnStart { get; set; }
    public string LastDirectory { get; set; } = string.Empty;

    // Skróty klawiszowe: identyfikator akcji -> gest (np. "Ctrl+O")
    public Dictionary<string, string> Shortcuts { get; set; } = [];

    [JsonIgnore]
    public bool HasValidVolume => Volume is >= 0 and <= 200;
}
