using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using LumenPlayer.App.Infrastructure;
using LumenPlayer.Core.Helpers;
using LumenPlayer.Core.Localization;
using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;
using LumenPlayer.Core.Transcription;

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
    public string NameLocalized => LocalizationService.Instance.T(Name);
    public string DescriptionLocalized => LocalizationService.Instance.T(Description);
    public override string ToString() => NameLocalized;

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
    public string CategoryLocalized => LocalizationService.Instance.T(Category);
    public string DisplayNameLocalized => LocalizationService.Instance.T(DisplayName);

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
    public string DisplayLocalized => LocalizationService.Instance.T(Display);
    public override string ToString() => DisplayLocalized;
}

public sealed class LanguageOption
{
    public LanguageOption(AppLanguage value, string display)
    {
        Value = value;
        Display = display;
    }

    public AppLanguage Value { get; }
    public string Display { get; }
    public override string ToString() => Display;
}

public sealed class AccentPreset
{
    public AccentPreset(string name, string hex)
    {
        Name = name;
        Hex = ThemeService.NormalizeAccent(hex);
        Brush = ThemeService.CreateBrush(ThemeService.ParseColor(Hex, Colors.Orange));
    }

    public string Name { get; }
    public string Hex { get; }
    public SolidColorBrush Brush { get; }
    public string NameLocalized => LocalizationService.Instance.T(Name);
}

/// <summary>Lista rodzin czcionek dostępnych w systemie (leniwie, raz na proces).</summary>
public static class FontFamilyCatalog
{
    public static IReadOnlyList<string> All { get; } = Load();

    private static IReadOnlyList<string> Load()
    {
        try
        {
            return Fonts.SystemFontFamilies
                .Select(family => family.Source)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }
        catch
        {
            return ["Segoe UI"];
        }
    }
}

public sealed class SettingsViewModel : ObservableObject
{
    private readonly AppPaths _paths;

    public SettingsViewModel(AppSettings source, AppPaths paths)
    {
        _paths = paths;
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

        _selectedTheme = ThemeCatalog.Resolve(source.AppearanceTheme);
        _accentColor = ThemeService.NormalizeAccent(source.AccentColor);
        _accentSoftPercent = Math.Clamp(source.AccentSoftPercent, 5, 60);
        _uiCornerRadius = Math.Clamp(source.UiCornerRadius, 0, 18);
        ShowAbMarkers = source.ShowAbMarkers;
        HighlightAbLoopRegion = source.HighlightAbLoopRegion;

        _uiFontFamily = ThemeService.NormalizeFontFamily(source.UiFontFamily);
        _uiFontSize = Math.Clamp(source.UiFontSize, 10, 18);
        _uiFontBold = source.UiFontBold;
        _uiFontItalic = source.UiFontItalic;
        _uiIconBold = source.UiIconBold;
        _uiIconItalic = source.UiIconItalic;
        SyncHsvFromHex(_accentColor);

        PreTranscribeBeforePlayback = source.PreTranscribeBeforePlayback;
        LiveTranscriptionEnabled = source.LiveTranscriptionEnabled;
        AutoCheckForUpdates = source.AutoCheckForUpdates;
        _selectedLanguage = LanguageOptions.FirstOrDefault(o => o.Value == LocalizationService.Parse(source.UiLanguage))
                            ?? LanguageOptions[0];

        TranscriptionModelDirectory = source.TranscriptionModelDirectory;
        TranscriptionThreads = source.TranscriptionThreads;
        SelectedTranscriptionPriority =
            PriorityOptions.FirstOrDefault(o => string.Equals(o.Value, source.TranscriptionPriority, StringComparison.OrdinalIgnoreCase))
            ?? PriorityOptions[0];
        _selectedTranscriptionLanguage = TranscriptionLanguageCatalog.Find(source.TranscriptionLanguage);
        RefreshTranscriptionModels(source.TranscriptionModel);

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

    // ---------------- Wygląd ----------------
    private ThemeOption _selectedTheme;
    public ThemeOption SelectedTheme
    {
        get => _selectedTheme;
        set => SetProperty(ref _selectedTheme, value);
    }

    private string _accentColor;
    private bool _syncingAccentHsv;
    private double _accentHue;
    private double _accentSaturation = 100;
    private double _accentValue = 100;

    public string AccentColor
    {
        get => _accentColor;
        set
        {
            if (!SetProperty(ref _accentColor, value)) return;
            if (!_syncingAccentHsv)
            {
                SyncHsvFromHex(value);
            }

            OnPropertyChanged(nameof(AccentBrush));
            OnPropertyChanged(nameof(AccentValidationText));
            OnPropertyChanged(nameof(AccentHexDisplay));
        }
    }

    /// <summary>Odcień 0–360 — sterowany wizualnym wyborem koloru.</summary>
    public double AccentHue
    {
        get => _accentHue;
        set
        {
            if (SetProperty(ref _accentHue, Math.Clamp(value, 0, 360)))
            {
                UpdateAccentFromHsv();
            }
        }
    }

    /// <summary>Nasycenie 0–100.</summary>
    public double AccentSaturation
    {
        get => _accentSaturation;
        set
        {
            if (SetProperty(ref _accentSaturation, Math.Clamp(value, 0, 100)))
            {
                UpdateAccentFromHsv();
            }
        }
    }

    /// <summary>Jasność 0–100.</summary>
    public double AccentValue
    {
        get => _accentValue;
        set
        {
            if (SetProperty(ref _accentValue, Math.Clamp(value, 0, 100)))
            {
                UpdateAccentFromHsv();
            }
        }
    }

    public string AccentHexDisplay => AccentColor.ToUpperInvariant();

    public SolidColorBrush AccentBrush =>
        ThemeService.CreateBrush(ThemeService.ParseColor(AccentColor, Colors.Orange));

    public string AccentValidationText => ThemeService.TryParseHex(AccentColor, out _)
        ? LocalizationService.Instance.T("Format: #RRGGBB lub #AARRGGBB.")
        : LocalizationService.Instance.T("Nieprawidłowy kolor — użyj np. #FFB454.");

    /// <summary>Ustawia kolor akcentu z bieżących suwaków HSV (bez wpisywania HEX).</summary>
    public void SetAccentFromHsv(double hue, double saturation, double value)
    {
        _syncingAccentHsv = true;
        try
        {
            _accentHue = Math.Clamp(hue, 0, 360);
            _accentSaturation = Math.Clamp(saturation, 0, 100);
            _accentValue = Math.Clamp(value, 0, 100);
            OnPropertyChanged(nameof(AccentHue));
            OnPropertyChanged(nameof(AccentSaturation));
            OnPropertyChanged(nameof(AccentValue));

            var rgb = ColorMath.ToRgb(new HsvColor(
                _accentHue,
                _accentSaturation / 100.0,
                _accentValue / 100.0));
            _accentColor = ColorMath.ToHex(rgb.Red, rgb.Green, rgb.Blue);
            OnPropertyChanged(nameof(AccentColor));
            OnPropertyChanged(nameof(AccentBrush));
            OnPropertyChanged(nameof(AccentValidationText));
            OnPropertyChanged(nameof(AccentHexDisplay));
        }
        finally
        {
            _syncingAccentHsv = false;
        }
    }

    private void UpdateAccentFromHsv()
    {
        if (_syncingAccentHsv) return;
        SetAccentFromHsv(_accentHue, _accentSaturation, _accentValue);
    }

    private void SyncHsvFromHex(string? hex)
    {
        if (!ThemeService.TryParseHex(hex, out var color)) return;
        var hsv = ColorMath.FromRgb(color.R, color.G, color.B);
        _syncingAccentHsv = true;
        try
        {
            _accentHue = Math.Round(hsv.Hue, 1);
            _accentSaturation = Math.Round(hsv.Saturation * 100, 1);
            _accentValue = Math.Round(hsv.Value * 100, 1);
            OnPropertyChanged(nameof(AccentHue));
            OnPropertyChanged(nameof(AccentSaturation));
            OnPropertyChanged(nameof(AccentValue));
        }
        finally
        {
            _syncingAccentHsv = false;
        }
    }

    private int _accentSoftPercent;
    public int AccentSoftPercent
    {
        get => _accentSoftPercent;
        set => SetProperty(ref _accentSoftPercent, Math.Clamp(value, 5, 60));
    }

    private double _uiCornerRadius;
    public double UiCornerRadius
    {
        get => _uiCornerRadius;
        set => SetProperty(ref _uiCornerRadius, Math.Clamp(value, 0, 18));
    }

    public bool ShowAbMarkers { get; set; }
    public bool HighlightAbLoopRegion { get; set; }

    // ---------------- Czcionka interfejsu ----------------

    private string _uiFontFamily;
    public string UiFontFamily
    {
        get => _uiFontFamily;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? "Segoe UI" : value.Trim();
            if (SetProperty(ref _uiFontFamily, normalized))
            {
                OnPropertyChanged(nameof(UiFontPreviewFamily));
            }
        }
    }

    private double _uiFontSize;
    public double UiFontSize
    {
        get => _uiFontSize;
        set
        {
            if (SetProperty(ref _uiFontSize, Math.Clamp(value, 10, 18)))
            {
                OnPropertyChanged(nameof(UiFontSizeText));
            }
        }
    }

    public string UiFontSizeText => $"{UiFontSize:0}";

    private bool _uiFontBold;
    public bool UiFontBold
    {
        get => _uiFontBold;
        set
        {
            if (SetProperty(ref _uiFontBold, value))
            {
                OnPropertyChanged(nameof(UiFontWeight));
            }
        }
    }

    private bool _uiFontItalic;
    public bool UiFontItalic
    {
        get => _uiFontItalic;
        set
        {
            if (SetProperty(ref _uiFontItalic, value))
            {
                OnPropertyChanged(nameof(UiFontStyle));
            }
        }
    }

    public FontWeight UiFontWeight => UiFontBold ? FontWeights.Bold : FontWeights.Normal;
    public FontStyle UiFontStyle => UiFontItalic ? FontStyles.Italic : FontStyles.Normal;

    private bool _uiIconBold;
    public bool UiIconBold
    {
        get => _uiIconBold;
        set
        {
            if (SetProperty(ref _uiIconBold, value))
            {
                OnPropertyChanged(nameof(UiIconWeight));
            }
        }
    }

    private bool _uiIconItalic;
    public bool UiIconItalic
    {
        get => _uiIconItalic;
        set
        {
            if (SetProperty(ref _uiIconItalic, value))
            {
                OnPropertyChanged(nameof(UiIconStyle));
            }
        }
    }

    public FontWeight UiIconWeight => UiIconBold ? FontWeights.Bold : FontWeights.Normal;
    public FontStyle UiIconStyle => UiIconItalic ? FontStyles.Italic : FontStyles.Normal;

    public FontFamily UiFontPreviewFamily
    {
        get
        {
            try
            {
                return new FontFamily(UiFontFamily);
            }
            catch
            {
                return new FontFamily("Segoe UI");
            }
        }
    }

    public IReadOnlyList<string> FontFamilies => FontFamilyCatalog.All;

    public bool PreTranscribeBeforePlayback { get; set; }
    public bool LiveTranscriptionEnabled { get; set; }
    public bool AutoCheckForUpdates { get; set; } = true;

    // ---------------- Język interfejsu ----------------

    public IReadOnlyList<LanguageOption> LanguageOptions { get; } =
    [
        new(AppLanguage.System, LocalizationService.Instance.T("Systemowy (eksperymentalny)")),
        new(AppLanguage.Polish, LocalizationService.Instance.T("Polski")),
        new(AppLanguage.English, LocalizationService.Instance.T("English"))
    ];

    private LanguageOption _selectedLanguage = null!;
    public LanguageOption SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            if (value is not null)
            {
                SetProperty(ref _selectedLanguage, value);
            }
        }
    }

    // ---------------- Wspólne ustawienia transkrypcji ----------------

    private TranscriptionLanguage _selectedTranscriptionLanguage = TranscriptionLanguageCatalog.All[0];
    public TranscriptionLanguage SelectedTranscriptionLanguage
    {
        get => _selectedTranscriptionLanguage;
        set
        {
            if (value is not null) SetProperty(ref _selectedTranscriptionLanguage, value);
        }
    }

    public IReadOnlyList<TranscriptionLanguage> TranscriptionLanguages => TranscriptionLanguageCatalog.All;

    public ObservableCollection<TranscriptionModelInfo> TranscriptionModels { get; } = [];

    private TranscriptionModelInfo? _selectedTranscriptionModel;
    public TranscriptionModelInfo? SelectedTranscriptionModel
    {
        get => _selectedTranscriptionModel;
        set
        {
            if (!SetProperty(ref _selectedTranscriptionModel, value)) return;
            UpdateTranscriptionModelHint();
        }
    }

    private string _transcriptionModelHint = string.Empty;
    public string TranscriptionModelHint
    {
        get => _transcriptionModelHint;
        private set => SetProperty(ref _transcriptionModelHint, value);
    }

    public string ResolvedModelsDirectory => _paths.ResolveModelsDirectory(TranscriptionModelDirectory);

    public void RefreshTranscriptionModels(string? preferredFileName = null)
    {
        IReadOnlyList<TranscriptionModelInfo> models;
        try
        {
            models = TranscriptionModelCatalog.Discover(ResolvedModelsDirectory, _paths.BundledModelsDirectory);
        }
        catch
        {
            models = [];
        }

        TranscriptionModels.Clear();
        foreach (var model in models)
        {
            TranscriptionModels.Add(model);
        }

        var preferred = preferredFileName
            ?? _selectedTranscriptionModel?.FileName
            ?? string.Empty;
        _selectedTranscriptionModel =
            TranscriptionModels.FirstOrDefault(m => m.IsInstalled &&
                                                    string.Equals(m.FileName, preferred, StringComparison.OrdinalIgnoreCase))
            ?? TranscriptionModels.FirstOrDefault(m => m.IsInstalled)
            ?? TranscriptionModels.FirstOrDefault(m => string.Equals(m.FileName, preferred, StringComparison.OrdinalIgnoreCase))
            ?? TranscriptionModels.FirstOrDefault();

        OnPropertyChanged(nameof(SelectedTranscriptionModel));
        OnPropertyChanged(nameof(ResolvedModelsDirectory));
        UpdateTranscriptionModelHint();
    }

    private void UpdateTranscriptionModelHint()
    {
        var model = _selectedTranscriptionModel;
        if (model is null)
        {
            TranscriptionModelHint = LocalizationService.Instance.F("Brak modeli whisper w folderze: {0}", ResolvedModelsDirectory);
            return;
        }

        TranscriptionModelHint = model.IsInstalled
            ? LocalizationService.Instance.F("{0} · {1} · gotowy", model.Name, TranscriptionModelInfo.FormatSize(model.SizeBytes))
            : model.DownloadUrl is null
                ? LocalizationService.Instance.F("Brak pliku modelu: {0}", model.FileName)
                : LocalizationService.Instance.F("Model {0} nie jest pobrany ({1}).", model.Name, model.SizeText);
    }

    public IReadOnlyList<ThemeOption> ThemeOptions => ThemeCatalog.All;

    public IReadOnlyList<AccentPreset> AccentPresets { get; } =
    [
        new("Bursztyn", "#FFB454"),
        new("Pomarańcz", "#FF8A4C"),
        new("Czerwień", "#FF6675"),
        new("Róż", "#FF6FAE"),
        new("Fiolet", "#B48CFF"),
        new("Błękit", "#5AA9FF"),
        new("Turkus", "#4FD8E8"),
        new("Zieleń", "#63D6A6"),
        new("Limonka", "#C6E85B")
    ];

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
        if (!ThemeService.TryParseHex(AccentColor, out _))
        {
            error = LocalizationService.Instance.T("Kolor akcentu jest nieprawidłowy. Użyj formatu #RRGGBB lub #AARRGGBB.");
            return false;
        }

        if (SelectedTheme is null)
        {
            error = LocalizationService.Instance.T("Wybierz motyw kolorystyczny.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(UiFontFamily))
        {
            error = LocalizationService.Instance.T("Wybierz rodzinę czcionki interfejsu.");
            return false;
        }

        var used = new Dictionary<string, ShortcutEditorViewModel>(StringComparer.OrdinalIgnoreCase);
        foreach (var shortcut in Shortcuts)
        {
            shortcut.Error = null;
            if (!Infrastructure.ShortcutFormatter.TryParse(shortcut.Gesture, out var parsed) || parsed is not { } gesture)
            {
                shortcut.Error = LocalizationService.Instance.T("Nieprawidłowy skrót");
                error = LocalizationService.Instance.F("Skrót „{0}” jest nieprawidłowy.", shortcut.DisplayName);
                return false;
            }

            var canonical = Infrastructure.ShortcutFormatter.ToStorage(gesture.Key, gesture.Modifiers);
            if (used.TryGetValue(canonical, out var conflict))
            {
                shortcut.Error = LocalizationService.Instance.F("Konflikt z „{0}”", conflict.DisplayName);
                conflict.Error = LocalizationService.Instance.F("Konflikt z „{0}”", shortcut.DisplayName);
                error = LocalizationService.Instance.F("Skrót {0} jest przypisany do kilku akcji.",
                    Infrastructure.ShortcutFormatter.Format(gesture));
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
        target.AppearanceTheme = (SelectedTheme ?? ThemeCatalog.All[0]).Key;
        target.AccentColor = ThemeService.NormalizeAccent(AccentColor);
        target.AccentSoftPercent = Math.Clamp(AccentSoftPercent, 5, 60);
        target.UiCornerRadius = Math.Clamp(UiCornerRadius, 0, 18);
        target.ShowAbMarkers = ShowAbMarkers;
        target.HighlightAbLoopRegion = HighlightAbLoopRegion;
        target.UiFontFamily = ThemeService.NormalizeFontFamily(UiFontFamily);
        target.UiFontSize = Math.Clamp(UiFontSize, 10, 18);
        target.UiFontBold = UiFontBold;
        target.UiFontItalic = UiFontItalic;
        target.UiIconBold = UiIconBold;
        target.UiIconItalic = UiIconItalic;
        target.PreTranscribeBeforePlayback = PreTranscribeBeforePlayback;
        target.LiveTranscriptionEnabled = LiveTranscriptionEnabled;
        target.AutoCheckForUpdates = AutoCheckForUpdates;
        target.UiLanguage = LocalizationService.ToStorage(SelectedLanguage?.Value ?? AppLanguage.System);
        target.TranscriptionModel = SelectedTranscriptionModel?.FileName ?? target.TranscriptionModel;
        target.TranscriptionLanguage = SelectedTranscriptionLanguage?.Code ?? "auto";
        target.TranscriptionModelDirectory = TranscriptionModelDirectory ?? string.Empty;
        target.TranscriptionThreads = Math.Clamp(TranscriptionThreads, 0, 16);
        target.TranscriptionPriority = SelectedTranscriptionPriority.Value;
        target.Shortcuts = Shortcuts.ToDictionary(s => s.Id, s => s.Gesture, StringComparer.Ordinal);
    }
}
