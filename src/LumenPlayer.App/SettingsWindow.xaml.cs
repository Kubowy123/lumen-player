using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LumenPlayer.App.Infrastructure;
using LumenPlayer.App.ViewModels;
using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;
using Microsoft.Win32;

namespace LumenPlayer.App;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _model;
    private readonly AppServices _services;
    private readonly AppSettings _originalAppearance;
    private bool _appearanceReady;
    private UpdateRelease? _availableUpdate;
    private bool _updateBusy;

    public SettingsWindow(SettingsViewModel model, AppServices services, bool openAbout = false)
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
        UpdateStatusText.Text = $"Zainstalowana wersja: {AppInfo.VersionDisplay}.";

        if (openAbout)
        {
            SettingsTabs.SelectedItem = AboutTab;
        }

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

    // ---------------------------------------------------------------
    // Aktualizacje
    // ---------------------------------------------------------------

    private async void CheckForUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (_updateBusy) return;

        _availableUpdate = null;
        InstallUpdateButton.Visibility = Visibility.Collapsed;
        UpdateNotesText.Visibility = Visibility.Collapsed;
        SetUpdateBusy(true, "Sprawdzanie aktualizacji…");

        try
        {
            var update = await _services.Updates.CheckForUpdateAsync();
            if (update is null)
            {
                UpdateStatusText.Text = $"Masz najnowszą wersję ({AppInfo.VersionDisplay}).";
                return;
            }

            _availableUpdate = update;
            UpdateStatusText.Text =
                $"Dostępna jest nowa wersja {update.Version}. Zainstalowana: {AppInfo.VersionDisplay}.";
            InstallUpdateButton.Visibility = Visibility.Visible;

            if (!string.IsNullOrWhiteSpace(update.Notes))
            {
                UpdateNotesText.Text = update.Notes.Trim();
                UpdateNotesText.Visibility = Visibility.Visible;
            }
        }
        catch (Exception ex)
        {
            _services.Logger.Warn($"Nie udało się sprawdzić aktualizacji: {ex.Message}");
            UpdateStatusText.Text =
                "Nie udało się sprawdzić aktualizacji. Sprawdź połączenie z internetem i spróbuj ponownie.";
        }
        finally
        {
            SetUpdateBusy(false);
        }
    }

    private async void InstallUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_updateBusy || _availableUpdate is not { } update) return;

        var confirmation = MessageBox.Show(
            this,
            $"Zainstalować wersję {update.Version}?\n\n" +
            "Lumen Player zostanie zamknięty, a po instalacji uruchomi się ponownie. " +
            "Ustawienia i historia odtwarzania zostaną zachowane.",
            AppInfo.Name,
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirmation != MessageBoxResult.Yes)
        {
            return;
        }

        SetUpdateBusy(true, "Pobieranie aktualizacji…");
        UpdateProgressBar.Visibility = Visibility.Visible;
        UpdateProgressBar.Value = 0;

        try
        {
            var progress = new Progress<double>(value =>
            {
                UpdateProgressBar.Value = value * 100;
                UpdateStatusText.Text = $"Pobieranie aktualizacji… {value:P0}";
            });

            var installerPath = await _services.Updates.DownloadInstallerAsync(update, progress);
            UpdateStatusText.Text = "Uruchamianie instalatora…";

            // Zapisz bieżące ustawienia, aby po restarcie wrócić do tego samego stanu.
            _model.ApplyTo(_services.Settings);
            _services.SaveSettings();

            _services.Updates.LaunchInstaller(installerPath, AppContext.BaseDirectory);
            Application.Current?.Shutdown();
        }
        catch (Exception ex)
        {
            _services.Logger.Error("Nie udało się zainstalować aktualizacji.", ex);
            UpdateStatusText.Text = "Nie udało się pobrać lub uruchomić aktualizacji. Spróbuj ponownie później.";
            MessageBox.Show(
                this,
                $"Nie udało się zainstalować aktualizacji:\n{ex.Message}",
                AppInfo.Name,
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            SetUpdateBusy(false);
        }
    }

    private void SetUpdateBusy(bool busy, string? status = null)
    {
        _updateBusy = busy;
        CheckUpdatesButton.IsEnabled = !busy;
        InstallUpdateButton.IsEnabled = !busy;
        if (!string.IsNullOrEmpty(status))
        {
            UpdateStatusText.Text = status;
        }

        if (!busy)
        {
            UpdateProgressBar.Visibility = Visibility.Collapsed;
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
