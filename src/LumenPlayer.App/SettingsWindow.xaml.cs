using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LumenPlayer.App.Infrastructure;
using LumenPlayer.App.ViewModels;
using LumenPlayer.Core.Models;
using Microsoft.Win32;

namespace LumenPlayer.App;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _model;
    private readonly AppServices _services;
    private readonly AppSettings _originalAppearance;
    private bool _appearanceReady;

    public SettingsWindow(SettingsViewModel model, AppServices services)
    {
        _model = model;
        _services = services;
        InitializeComponent();
        DataContext = _model;
        _originalAppearance = new AppSettings
        {
            AppearanceTheme = services.Settings.AppearanceTheme,
            AccentColor = services.Settings.AccentColor,
            AccentSoftPercent = services.Settings.AccentSoftPercent,
            UiCornerRadius = services.Settings.UiCornerRadius,
            UiFontFamily = services.Settings.UiFontFamily,
            UiFontSize = services.Settings.UiFontSize,
            UiFontBold = services.Settings.UiFontBold,
            UiFontItalic = services.Settings.UiFontItalic,
            UiIconBold = services.Settings.UiIconBold,
            UiIconItalic = services.Settings.UiIconItalic
        };
        VersionText.Text = $"{AppInfo.Name} {AppInfo.VersionDisplay}";
        EnginePathText.Text = _services.MpvPath ?? "Nie znaleziono mpv.exe";
        MpvStateText.Text = _services.MpvPath is null
            ? "Silnik mpv nie jest dostępny. Umieść mpv.exe w folderze „mpv” obok aplikacji."
            : "Silnik mpv jest gotowy.";
        DataPathText.Text = _services.Paths.RootDirectory;
        ScreenshotPathText.Text = _services.Settings.ScreenshotDirectory;

        Loaded += (_, _) =>
        {
            _model.SelectedHardware = HardwareOption.All.FirstOrDefault(o => o.Mode == _services.Settings.HardwareDecoding)
                                      ?? HardwareOption.All[0];
            HardwareCombo.SelectedItem = _model.SelectedHardware;
            UpdateHardwareDescription();
            _appearanceReady = true;
        };
    }

    // ---------------------------------------------------------------
    // Wygląd — podgląd na żywo
    // ---------------------------------------------------------------

    private void PreviewAppearance(string? accentOverride = null)
    {
        if (!_appearanceReady) return;
        var theme = _model.SelectedTheme ?? ThemeCatalog.All[0];
        ThemeService.Apply(
            theme,
            accentOverride ?? _model.AccentColor,
            _model.AccentSoftPercent,
            _model.UiCornerRadius,
            _model.UiFontFamily,
            _model.UiFontSize,
            _model.UiFontBold,
            _model.UiFontItalic,
            _model.UiIconBold,
            _model.UiIconItalic);
    }

    private void ThemeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        PreviewAppearance();
    }

    private void AccentBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_appearanceReady) return;
        if (ThemeService.TryParseHex(AccentBox.Text, out _))
        {
            PreviewAppearance(AccentBox.Text);
        }
    }

    private void AccentIntensitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        PreviewAppearance();
    }

    private void CornerSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        PreviewAppearance();
    }

    private void AccentPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string hex }) return;
        _model.AccentColor = hex;
        AccentBox.Text = hex;
        PreviewAppearance(hex);
    }

    private void OpenAccentPicker_Click(object sender, RoutedEventArgs e)
    {
        AccentPickerPopup.IsOpen = true;
    }

    private void CloseAccentPicker_Click(object sender, RoutedEventArgs e)
    {
        AccentPickerPopup.IsOpen = false;
    }

    private void AccentHsvSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_appearanceReady) return;
        _model.SetAccentFromHsv(AccentHueSlider.Value, AccentSaturationSlider.Value, AccentValueSlider.Value);
        AccentBox.Text = _model.AccentColor;
        PreviewAppearance(_model.AccentColor);
    }

    private void FontFamilyCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_appearanceReady) return;
        PreviewAppearance();
    }

    private void UiFontSizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_appearanceReady) return;
        PreviewAppearance();
    }

    private void FontStyleCheck_Click(object sender, RoutedEventArgs e)
    {
        if (!_appearanceReady) return;
        PreviewAppearance();
    }

    private void RevertAppearance()
    {
        ThemeService.Apply(_originalAppearance);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (DialogResult != true)
        {
            RevertAppearance();
        }
    }

    private void UpdateHardwareDescription()
    {
        HardwareDescription.Text = _model.SelectedHardware.Description;
    }

    private void HardwareCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_model.SelectedHardware is null) return;
        UpdateHardwareDescription();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // ignore
        }
    }

    private void ShortcutBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.Tab or Key.Escape) return;

        if (key is Key.Back or Key.Delete)
        {
            if (sender is System.Windows.Controls.TextBox box && box.DataContext is ShortcutEditorViewModel shortcut)
            {
                e.Handled = true;
                shortcut.Gesture = string.Empty;
                shortcut.Error = "Skrót nie może być pusty";
            }

            return;
        }

        if (!ShortcutFormatter.IsValid(key)) return;

        if (sender is System.Windows.Controls.TextBox textBox && textBox.DataContext is ShortcutEditorViewModel editor)
        {
            e.Handled = true;
            var gesture = ShortcutFormatter.ToStorage(key, Keyboard.Modifiers);
            editor.Gesture = gesture;
            editor.Error = null;
        }
    }

    private void ResetShortcuts_Click(object sender, RoutedEventArgs e)
    {
        _model.ResetShortcuts();
    }

    private void BrowseScreenshotFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Wybierz folder zrzutów ekranu",
            InitialDirectory = Directory.Exists(_model.ScreenshotDirectory)
                ? _model.ScreenshotDirectory
                : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
        };

        if (dialog.ShowDialog() == true)
        {
            _model.ScreenshotDirectory = dialog.FolderName;
            ScreenshotPathText.Text = dialog.FolderName;
            FolderBox.Text = dialog.FolderName;
        }
    }

    private void BrowseModelsFolder_Click(object sender, RoutedEventArgs e)
    {
        var initial = string.IsNullOrWhiteSpace(_model.TranscriptionModelDirectory)
            ? _services.Paths.ModelsDirectory
            : Environment.ExpandEnvironmentVariables(_model.TranscriptionModelDirectory);
        var dialog = new OpenFolderDialog
        {
            Title = "Wybierz folder modeli whisper",
            InitialDirectory = Directory.Exists(initial)
                ? initial
                : _services.Paths.ModelsDirectory
        };

        if (dialog.ShowDialog() == true)
        {
            _model.TranscriptionModelDirectory = dialog.FolderName;
            ModelsFolderBox.Text = dialog.FolderName;
            _model.RefreshTranscriptionModels();
        }
    }

    private void RefreshModels_Click(object sender, RoutedEventArgs e)
    {
        _model.RefreshTranscriptionModels();
    }

    private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
    {        OpenPath(_services.Paths.RootDirectory);
    }

    private void OpenLogsFolder_Click(object sender, RoutedEventArgs e)
    {
        OpenPath(_services.Paths.LogsDirectory);
    }

    private static void OpenPath(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch
        {
            // ignore
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        RevertAppearance();
        DialogResult = false;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!_model.Validate(out var error))
        {
            MessageBox.Show(this, error ?? "Ustawienia są nieprawidłowe.", AppInfo.Name,
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!string.IsNullOrWhiteSpace(_model.ScreenshotDirectory) &&
            !Directory.Exists(_model.ScreenshotDirectory))
        {
            try
            {
                Directory.CreateDirectory(_model.ScreenshotDirectory);
            }
            catch
            {
                MessageBox.Show(this, "Nie można utworzyć wybranego folderu zrzutów ekranu.",
                    AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        ThemeService.Apply(
            _model.SelectedTheme ?? ThemeCatalog.All[0],
            _model.AccentColor,
            _model.AccentSoftPercent,
            _model.UiCornerRadius,
            _model.UiFontFamily,
            _model.UiFontSize,
            _model.UiFontBold,
            _model.UiFontItalic,
            _model.UiIconBold,
            _model.UiIconItalic);
        DialogResult = true;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        RevertAppearance();
        DialogResult = false;
    }
}
