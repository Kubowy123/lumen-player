using System.Collections.ObjectModel;
using LumenPlayer.Core.Helpers;
using LumenPlayer.Core.Models;

namespace LumenPlayer.App.ViewModels;

public sealed class HardwareOption
{
    public HardwareOption(HardwareDecodingMode mode, string name, string description)
    {
        Mode = mode;
        Name = name;
        Description = description;
    }

    public HardwareDecodingMode Mode { get; }
    public string Name { get; }
    public string Description { get; }
    public override string ToString() => Name;

    public static IReadOnlyList<HardwareOption> All { get; } =
    [
        new(HardwareDecodingMode.AutoSafe, "Automatyczne (bezpieczne)", "Najlepsza zgodność — mpv sam wybierze dekoder."),
        new(HardwareDecodingMode.Auto, "Automatyczne (agresywne)", "Wymusza przyspieszenie sprzętowe, jeśli dostępne."),
        new(HardwareDecodingMode.D3D11Va, "D3D11VA", "Dekodowanie przez Direct3D 11."),
        new(HardwareDecodingMode.Dxva2, "DXVA2", "Starsze dekodowanie sprzętowe DirectX."),
        new(HardwareDecodingMode.None, "Programowe", "Dekodowanie wyłącznie na CPU.")
    ];
}

public sealed class ShortcutEditorViewModel : ObservableObject
{
    private string _gesture;
    private string? _error;

    public ShortcutEditorViewModel(ShortcutActionDefinition definition, string gesture)
    {
        Id = definition.Id;
        Category = definition.Category;
        DisplayName = definition.DisplayName;
        DefaultGesture = definition.DefaultGesture;
        _gesture = gesture;
    }

    public string Id { get; }
    public string Category { get; }
    public string DisplayName { get; }
    public string DefaultGesture { get; }

    public string Gesture
    {
        get => _gesture;
        set
        {
            if (SetProperty(ref _gesture, value))
            {
                GestureDisplay = Infrastructure.ShortcutFormatter.Format(value);
                Error = null;
            }
        }
    }

    private string _gestureDisplay = "—";
    public string GestureDisplay
    {
        get => _gestureDisplay;
        private set => SetProperty(ref _gestureDisplay, value);
    }

    public string? Error
    {
        get => _error;
        set => SetProperty(ref _error, value);
    }

    public bool IsModified => !string.Equals(Gesture, DefaultGesture, StringComparison.Ordinal);
}

public sealed class PriorityOption
{
    public PriorityOption(string value, string display)
    {
        Value = value;
        Display = display;
    }

    public string Value { get; }
    public string Display { get; }
    public override string ToString() => Display;
}

public sealed class SettingsViewModel : ObservableObject
{
    public SettingsViewModel(AppSettings source)
    {
        ResumePlayback = source.ResumePlayback;
        AutoPlayNext = source.AutoPlayNext;
        RememberAudioTracks = source.RememberAudioTracks;
        RestorePlaylistOnStart = source.RestorePlaylistOnStart;
        AlwaysOnTop = source.AlwaysOnTop;
        ShowSidePanel = source.ShowSidePanel;
        AutoLoadSubtitles = source.AutoLoadSubtitles;
        ScreenshotWithSubtitles = source.ScreenshotWithSubtitles;
        ScreenshotDirectory = string.IsNullOrWhiteSpace(source.ScreenshotDirectory)
            ? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
            : source.ScreenshotDirectory;
        SubtitleFontSize = source.SubtitleFontSize;
        SubtitlePosition = source.SubtitlePosition;
        SubtitleDelayMs = source.SubtitleDelayMs;
        SubtitleColor = source.SubtitleColor;
        SubtitlesVisible = source.SubtitlesVisible;
        SelectedHardware = HardwareOption.All.FirstOrDefault(o => o.Mode == source.HardwareDecoding) ?? HardwareOption.All[0];

        TranscriptionModelDirectory = source.TranscriptionModelDirectory;
        TranscriptionThreads = source.TranscriptionThreads;
        SelectedTranscriptionPriority =
            PriorityOptions.FirstOrDefault(o => string.Equals(o.Value, source.TranscriptionPriority, StringComparison.OrdinalIgnoreCase))
            ?? PriorityOptions[0];

        foreach (var definition in ShortcutActions.All)
        {
            var gesture = source.Shortcuts.TryGetValue(definition.Id, out var saved)
                ? saved
                : definition.DefaultGesture;
            Shortcuts.Add(new ShortcutEditorViewModel(definition, gesture));
        }
    }

    public bool ResumePlayback { get; set; }
    public bool AutoPlayNext { get; set; }
    public bool RememberAudioTracks { get; set; }
    public bool RestorePlaylistOnStart { get; set; }
    public bool AlwaysOnTop { get; set; }
    public bool ShowSidePanel { get; set; }
    public bool AutoLoadSubtitles { get; set; }
    public bool ScreenshotWithSubtitles { get; set; }
    public string ScreenshotDirectory { get; set; }
    public double SubtitleFontSize { get; set; }
    public double SubtitlePosition { get; set; }
    public int SubtitleDelayMs { get; set; }
    public string SubtitleColor { get; set; }
    public bool SubtitlesVisible { get; set; }
    public HardwareOption SelectedHardware { get; set; }

    public string TranscriptionModelDirectory { get; set; }
    public int TranscriptionThreads { get; set; }
    public PriorityOption SelectedTranscriptionPriority { get; set; }

    public IReadOnlyList<PriorityOption> PriorityOptions { get; } =
    [
        new("BelowNormal", "Niższy niż normalny (zalecane)"),
        new("Idle", "Najniższy"),
        new("Normal", "Normalny")
    ];

    public IReadOnlyList<HardwareOption> HardwareOptions => HardwareOption.All;

    public ObservableCollection<ShortcutEditorViewModel> Shortcuts { get; } = [];

    public void ResetShortcuts()
    {
        foreach (var shortcut in Shortcuts)
        {
            shortcut.Gesture = shortcut.DefaultGesture;
            shortcut.Error = null;
        }
    }

    public bool Validate(out string? error)
    {
        error = null;
        var used = new Dictionary<string, ShortcutEditorViewModel>(StringComparer.OrdinalIgnoreCase);
        foreach (var shortcut in Shortcuts)
        {
            shortcut.Error = null;
            if (!Infrastructure.ShortcutFormatter.TryParse(shortcut.Gesture, out var parsed) || parsed is not { } gesture)
            {
                shortcut.Error = "Nieprawidłowy skrót";
                error = $"Skrót „{shortcut.DisplayName}” jest nieprawidłowy.";
                return false;
            }

            var canonical = Infrastructure.ShortcutFormatter.ToStorage(gesture.Key, gesture.Modifiers);
            if (used.TryGetValue(canonical, out var conflict))
            {
                shortcut.Error = $"Konflikt z „{conflict.DisplayName}”";
                conflict.Error = $"Konflikt z „{shortcut.DisplayName}”";
                error = $"Skrót {Infrastructure.ShortcutFormatter.Format(gesture)} jest przypisany do kilku akcji.";
                return false;
            }

            used[canonical] = shortcut;
        }

        return true;
    }

    public void ApplyTo(AppSettings target)
    {
        target.ResumePlayback = ResumePlayback;
        target.AutoPlayNext = AutoPlayNext;
        target.RememberAudioTracks = RememberAudioTracks;
        target.RestorePlaylistOnStart = RestorePlaylistOnStart;
        target.AlwaysOnTop = AlwaysOnTop;
        target.ShowSidePanel = ShowSidePanel;
        target.AutoLoadSubtitles = AutoLoadSubtitles;
        target.ScreenshotWithSubtitles = ScreenshotWithSubtitles;
        target.ScreenshotDirectory = ScreenshotDirectory;
        target.SubtitleFontSize = Math.Clamp(SubtitleFontSize, 8, 160);
        target.SubtitlePosition = Math.Clamp(SubtitlePosition, 0, 100);
        target.SubtitleDelayMs = Math.Clamp(SubtitleDelayMs, -30000, 30000);
        target.SubtitleColor = SubtitleColor;
        target.SubtitlesVisible = SubtitlesVisible;
        target.HardwareDecoding = SelectedHardware.Mode;
        target.TranscriptionModelDirectory = TranscriptionModelDirectory ?? string.Empty;
        target.TranscriptionThreads = Math.Clamp(TranscriptionThreads, 0, 16);
        target.TranscriptionPriority = SelectedTranscriptionPriority.Value;
        target.Shortcuts = Shortcuts.ToDictionary(s => s.Id, s => s.Gesture, StringComparer.Ordinal);
    }
}
