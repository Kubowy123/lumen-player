using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using LumenPlayer.App.Infrastructure;
using LumenPlayer.App.ViewModels;
using LumenPlayer.Core.Localization;
using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;

namespace LumenPlayer.App;

/// <summary>
/// Okno główne. Warstwa WPF nie może rysować nad oknem HwndHost (mpv),
/// dlatego kontrolki znajdują się poza obszarem wideo, a gesty nad obrazem
/// są przechwytywane przez globalny hook myszy.
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly AppServices _services;
    private readonly DispatcherTimer _fullscreenTimer;
    private readonly DispatcherTimer _volumeOsdTimer;
    private readonly DispatcherTimer _geometryTimer;

    private VideoMouseHook? _mouseHook;
    private bool _isClosing;
    private bool _shutdownComplete;
    private bool _isFullscreen;
    private Rect _normalBounds;
    private bool _wasMaximized;
    private bool _sidePanelWasOpen;
    private Rect _miniBounds;
    private bool _miniWasApplied;
    private double _savedTitleBarHeight = 48;
    private double _savedStatusBarHeight = 28;
    private double _savedPlayerBarHeight = 132;
    private UpdateRelease? _startupUpdate;
    private bool _startupUpdateBusy;
    private bool _startupUpdateDismissed;
    private bool _seekPointerDown;
    private double _seekGrabOffsetX;
    private DateTime _lastScrubSeekUtc = DateTime.MinValue;

    public MainWindow(MainViewModel viewModel, AppServices services)
    {
        _vm = viewModel;
        _services = services;
        InitializeComponent();
        DataContext = _vm;

        // Pasek postępu obsługujemy w całości ręcznie: kliknięcie natychmiast ustawia
        // pozycję i przechwytuje wskaźnik, więc od razu można przeciągać i swobodnie
        // przewijać bez puszczania przycisku myszy.
        SeekSlider.AddHandler(
            PreviewMouseLeftButtonDownEvent,
            new MouseButtonEventHandler(SeekSlider_PreviewMouseLeftButtonDown),
            handledEventsToo: true);
        SeekSlider.AddHandler(
            PreviewMouseLeftButtonUpEvent,
            new MouseButtonEventHandler(SeekSlider_PreviewMouseLeftButtonUp),
            handledEventsToo: true);
        SeekSlider.AddHandler(
            PreviewMouseMoveEvent,
            new MouseEventHandler(SeekSlider_PreviewMouseMove),
            handledEventsToo: true);
        SeekSlider.LostMouseCapture += SeekSlider_LostMouseCapture;

        TitleBar.Visibility = Visibility.Visible;
        _savedTitleBarHeight = 48;
        _savedStatusBarHeight = 28;
        _savedPlayerBarHeight = 132;

        _fullscreenTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2400) };
        _fullscreenTimer.Tick += (_, _) =>
        {
            if (!_isFullscreen) return;
            if (PlayerBar.IsMouseOver)
            {
                _fullscreenTimer.Start();
                return;
            }

            _fullscreenTimer.Stop();
            AnimateHeight(PlayerBar, PlayerBar.MaxHeight, 0, 170);
        };

        _volumeOsdTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1300) };
        _volumeOsdTimer.Tick += (_, _) =>
        {
            _volumeOsdTimer.Stop();
            VolumeOsd.Visibility = Visibility.Collapsed;
        };

        _geometryTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _geometryTimer.Tick += (_, _) =>
        {
            _geometryTimer.Stop();
            SaveGeometry();
        };

        RestoreWindowGeometry();

        _vm.FullscreenChanged += OnFullscreenChanged;
        _vm.MiniPlayerChanged += OnMiniPlayerChanged;
        _vm.SettingsRequested += OnSettingsRequested;
        _vm.PropertyChanged += OnViewModelPropertyChanged;

        Loaded += OnLoaded;
        Closing += OnClosing;
        StateChanged += OnStateChanged;
        SizeChanged += (_, _) => ScheduleGeometrySave();
        LocationChanged += (_, _) => ScheduleGeometrySave();
        SourceInitialized += OnSourceInitialized;

        AllowDrop = true;
        DragOver += OnDragOver;
        Drop += OnDrop;

        Topmost = _vm.AlwaysOnTop;
    }

    // ---------------------------------------------------------------
    // Start i geometria
    // ---------------------------------------------------------------

    private void RestoreWindowGeometry()
    {
        var settings = _services.Settings;
        var width = Math.Clamp(settings.WindowWidth, MinWidth, SystemParameters.VirtualScreenWidth);
        var height = Math.Clamp(settings.WindowHeight, MinHeight, SystemParameters.VirtualScreenHeight);
        Width = width;
        Height = height;

        var hasPosition = !double.IsNaN(settings.WindowLeft) && !double.IsNaN(settings.WindowTop);
        if (hasPosition &&
            settings.WindowLeft > SystemParameters.VirtualScreenLeft - 40 &&
            settings.WindowTop > SystemParameters.VirtualScreenTop - 40 &&
            settings.WindowLeft < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 120 &&
            settings.WindowTop < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 80)
        {
            Left = settings.WindowLeft;
            Top = settings.WindowTop;
        }
        else
        {
            var work = SystemParameters.WorkArea;
            Left = work.Left + (work.Width - width) / 2;
            Top = work.Top + (work.Height - height) / 2;
        }

        if (settings.WindowMaximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        _vm.PropertyChanged -= OnViewModelPropertyChanged;
        _vm.PropertyChanged += OnViewModelPropertyChanged;

        ApplySidePanel(_vm.IsSidePanelOpen, animate: false);
        UpdateMaximizeGlyph();

        if (_vm.AlwaysOnTop) Topmost = true;

        await Dispatcher.Yield(DispatcherPriority.Loaded);
        var handle = VideoSurface.VideoHandle;
        for (var attempt = 0; attempt < 12 && handle == IntPtr.Zero; attempt++)
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            VideoSurface.UpdateLayout();
            handle = VideoSurface.VideoHandle;
        }

        _mouseHook = new VideoMouseHook(GetVideoScreenBounds, IsMouseHookActive);
        _mouseHook.Install();
        _mouseHook.LeftClick += (_, _) => _ = _vm.TogglePlayPauseAsync();
        _mouseHook.DoubleClick += (_, _) => _vm.ToggleFullscreen();
        _mouseHook.RightClick += (_, _) => _vm.ToggleSidePanel();
        _mouseHook.MiddleClick += (_, _) => _vm.ToggleMute();
        _mouseHook.Wheel += OnVideoWheel;
        _mouseHook.DragStart += OnVideoDragStart;
        _mouseHook.DragMove += OnVideoDragMove;
        _mouseHook.DragEnd += OnVideoDragEnd;
        _mouseHook.MouseMoved += OnVideoMouseMoved;

        if (_vm.Settings.MiniPlayer)
        {
            _vm.ToggleMiniPlayer();
        }

        await _vm.InitializeAsync(handle);

        if (_services.Settings.AutoCheckForUpdates)
        {
            _ = CheckForUpdatesOnStartupAsync();
        }
    }

    private Rect? GetVideoScreenBounds()
    {
        if (!_vm.IsVideoSurfaceVisible || !VideoSurface.IsVisible)
        {
            return null;
        }

        return VideoSurface.TryGetScreenBounds(out var bounds) ? bounds : null;
    }

    private bool IsMouseHookActive()
    {
        return !_isClosing && IsActive && IsVisible && WindowState != WindowState.Minimized;
    }

    private void ScheduleGeometrySave()
    {
        if (_isFullscreen || _vm.IsMiniPlayer) return;
        _geometryTimer.Stop();
        _geometryTimer.Start();
    }

    private void SaveGeometry()
    {
        if (_isFullscreen || _vm.IsMiniPlayer) return;
        if (WindowState == WindowState.Minimized) return;
        _vm.UpdateWindowState(
            RestoreBounds.Width > 0 ? RestoreBounds.Width : Width,
            RestoreBounds.Height > 0 ? RestoreBounds.Height : Height,
            WindowState == WindowState.Maximized ? RestoreBounds.Left : Left,
            WindowState == WindowState.Maximized ? RestoreBounds.Top : Top,
            WindowState == WindowState.Maximized);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        var dark = 1;
        NativeMethods.DwmSetWindowAttribute(handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
        var round = NativeMethods.DWMWCP_ROUND;
        NativeMethods.DwmSetWindowAttribute(handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
    }

    // ---------------------------------------------------------------
    // Zdarzenia modelu widoku
    // ---------------------------------------------------------------

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.AlwaysOnTop):
                Topmost = _vm.AlwaysOnTop;
                break;
            case nameof(MainViewModel.IsSidePanelOpen):
                if (!_isFullscreen && !_vm.IsMiniPlayer)
                {
                    ApplySidePanel(_vm.IsSidePanelOpen, animate: true);
                }

                break;
            case nameof(MainViewModel.Volume):
            case nameof(MainViewModel.Muted):
                ShowVolumeOsd();
                break;
        }
    }

    private void OnSettingsRequested(object? sender, EventArgs e)
    {
        _services.Logger.Info("Otwieranie okna ustawień.");
        OpenSettingsWindow();
    }

    private async Task CheckForUpdatesOnStartupAsync()
    {
        try
        {
            var update = await _services.Updates.CheckForUpdateAsync();
            if (update is null || _isClosing || !IsLoaded)
            {
                return;
            }

            ShowUpdateBanner(update);
        }
        catch (Exception ex)
        {
            _services.Logger.Warn($"Nie udało się sprawdzić aktualizacji przy starcie: {ex.Message}");
        }
    }

    private void ShowUpdateBanner(UpdateRelease update)
    {
        _startupUpdate = update;
        _startupUpdateDismissed = false;
        UpdateBannerTitle.Text = LocalizationService.Instance.F("Dostępna aktualizacja {0}", update.Version);
        UpdateBannerDetail.Text =
            LocalizationService.Instance.F("Masz {0}. Kliknij „Zainstaluj” — Lumen uruchomi się ponownie.", AppInfo.VersionDisplay);
        UpdateBannerInstallButton.Content = LocalizationService.Instance.T("Zainstaluj");
        UpdateBannerInstallButton.IsEnabled = true;
        UpdateBannerCloseButton.IsEnabled = true;
        UpdateBannerProgress.IsIndeterminate = false;
        UpdateBannerProgress.Visibility = Visibility.Collapsed;
        RefreshUpdateBannerVisibility();
    }

    private void RefreshUpdateBannerVisibility()
    {
        var show = _startupUpdate is not null &&
                   !_startupUpdateDismissed &&
                   !_isFullscreen &&
                   !_vm.IsMiniPlayer &&
                   !_isClosing;
        UpdateBanner.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateBannerClose_Click(object sender, RoutedEventArgs e)
    {
        _startupUpdateDismissed = true;
        RefreshUpdateBannerVisibility();
    }

    private async void UpdateBannerInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_startupUpdateBusy || _startupUpdate is not { } update) return;

        _startupUpdateBusy = true;
        UpdateBannerInstallButton.IsEnabled = false;
        UpdateBannerCloseButton.IsEnabled = false;
        UpdateBannerProgress.Value = 0;
        UpdateBannerProgress.Visibility = Visibility.Visible;
        UpdateBannerTitle.Text = LocalizationService.Instance.F("Pobieranie aktualizacji {0}…", update.Version);
        UpdateBannerDetail.Text = LocalizationService.Instance.T("Pobieranie…");

        try
        {
            var progress = new Progress<double>(value =>
            {
                UpdateBannerProgress.Value = value * 100;
                UpdateBannerDetail.Text = LocalizationService.Instance.F("Pobieranie… {0}", value.ToString("P0"));
            });

            var installerPath = await _services.Updates.DownloadInstallerAsync(update, progress);
            UpdateBannerTitle.Text = LocalizationService.Instance.T("Instalowanie aktualizacji…");
            UpdateBannerDetail.Text = LocalizationService.Instance.T("Lumen zostanie zamknięty i uruchomi się ponownie.");
            UpdateBannerProgress.IsIndeterminate = true;

            _services.SaveSettings();
            _services.Updates.LaunchInstaller(installerPath, AppContext.BaseDirectory);
            Application.Current?.Shutdown();
        }
        catch (Exception ex)
        {
            _services.Logger.Error("Nie udało się zainstalować aktualizacji.", ex);
            _startupUpdateBusy = false;
            UpdateBannerProgress.IsIndeterminate = false;
            UpdateBannerProgress.Visibility = Visibility.Collapsed;
            UpdateBannerInstallButton.Content = LocalizationService.Instance.T("Spróbuj ponownie");
            UpdateBannerInstallButton.IsEnabled = true;
            UpdateBannerCloseButton.IsEnabled = true;
            UpdateBannerTitle.Text = LocalizationService.Instance.T("Nie udało się pobrać aktualizacji");
            UpdateBannerDetail.Text = LocalizationService.Instance.T("Sprawdź połączenie z internetem i spróbuj ponownie.");
        }
    }

    private async void OpenSettingsWindow(bool openAbout = false)
    {
        var model = new SettingsViewModel(_services.Settings, _services.Paths);
        var window = new SettingsWindow(model, _services, openAbout) { Owner = this };
        if (window.ShowDialog() == true)
        {
            await _vm.ApplySettingsAsync(model);
        }
    }

    private void LanguageButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { ContextMenu: { } menu } button)
        {
            return;
        }

        var current = LocalizationService.ToStorage(LocalizationService.Instance.SelectedLanguage);
        foreach (var item in menu.Items)
        {
            if (item is MenuItem { Tag: string tag } menuItem)
            {
                menuItem.IsChecked = string.Equals(tag, current, StringComparison.OrdinalIgnoreCase);
            }
        }

        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void LanguageMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: string tag })
        {
            return;
        }

        var language = LocalizationService.Parse(tag);
        if (LocalizationService.Instance.SelectedLanguage == language)
        {
            return;
        }

        LocalizationService.Instance.SetLanguage(language);
        _services.Settings.UiLanguage = LocalizationService.ToStorage(language);
        _services.SaveSettings();
        _vm.RefreshLocalization();
        _vm.ShowToast(LocalizationService.Instance.T("Język interfejsu został zmieniony."), osd: false);
    }

    // ---------------------------------------------------------------
    // Tryb pełnoekranowy
    // ---------------------------------------------------------------

    private void OnFullscreenChanged(object? sender, bool fullscreen)
    {
        if (fullscreen)
        {
            EnterFullscreen();
        }
        else
        {
            ExitFullscreen();
        }
    }

    private void EnterFullscreen()
    {
        if (_isFullscreen) return;
        if (_vm.IsMiniPlayer)
        {
            _vm.ToggleMiniPlayer();
        }

        _isFullscreen = true;
        _normalBounds = new Rect(Left, Top, Width, Height);
        _wasMaximized = WindowState == WindowState.Maximized;
        _sidePanelWasOpen = _vm.IsSidePanelOpen;

        WindowState = WindowState.Normal;
        Topmost = true;
        SidePanel.Visibility = Visibility.Collapsed;
        SidePanel.Width = 0;
        StatusBar.Visibility = Visibility.Collapsed;
        RefreshUpdateBannerVisibility();

        AnimateHeight(TitleBar, _savedTitleBarHeight, 0, 160, () => TitleBar.Visibility = Visibility.Collapsed);

        PlayerBar.Visibility = Visibility.Visible;
        PlayerBar.MaxHeight = _savedPlayerBarHeight;
        _fullscreenTimer.Stop();
        _fullscreenTimer.Start();

        ApplyFullscreenBounds();
        ApplyWindowCorner(false);
        UpdateSidePanelButtonState(false);
    }

    private void ExitFullscreen()
    {
        if (!_isFullscreen) return;
        _isFullscreen = false;
        _fullscreenTimer.Stop();

        TitleBar.Visibility = Visibility.Visible;
        AnimateHeight(TitleBar, 0, _savedTitleBarHeight, 160);
        StatusBar.Visibility = Visibility.Visible;
        PlayerBar.Visibility = Visibility.Visible;
        RefreshUpdateBannerVisibility();
        AnimateHeight(PlayerBar, PlayerBar.MaxHeight, _savedPlayerBarHeight, 160);

        Topmost = _vm.AlwaysOnTop;
        ApplyWindowCorner(true);

        if (_wasMaximized)
        {
            WindowState = WindowState.Maximized;
        }
        else
        {
            Left = _normalBounds.Left;
            Top = _normalBounds.Top;
            Width = _normalBounds.Width;
            Height = _normalBounds.Height;
        }

        ApplySidePanel(_vm.IsSidePanelOpen, animate: true);
        ScheduleGeometrySave();
    }

    private void ApplyFullscreenBounds()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;

        var monitor = NativeMethods.MonitorFromWindow(handle, NativeMethods.MONITOR_DEFAULTTONEAREST);
        var info = new NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFO>() };
        if (!NativeMethods.GetMonitorInfo(monitor, ref info)) return;

        var rect = info.rcMonitor;
        const uint flags = 0x0004 /* SWP_NOZORDER */ | 0x0020 /* SWP_FRAMECHANGED */ | 0x0040 /* SWP_SHOWWINDOW */;
        NativeMethods.SetWindowPos(handle, IntPtr.Zero, rect.Left, rect.Top, rect.Width, rect.Height, flags);
    }

    private void ApplyWindowCorner(bool rounded)
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        var preference = rounded ? NativeMethods.DWMWCP_ROUND : NativeMethods.DWMWCP_DONOTROUND;
        NativeMethods.DwmSetWindowAttribute(handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
    }

    private void UpdateSidePanelButtonState(bool enabled)
    {
        // Panel boczny jest niedostępny w trybie pełnoekranowym; przycisk pozostaje
        // widoczny, ale jego stan odzwierciedla faktyczną widoczność panelu.
        if (!enabled)
        {
            return;
        }
    }

    private void OnVideoMouseMoved(object? sender, Point screenPoint)
    {
        if (!_isFullscreen) return;
        if (PlayerBar.MaxHeight < 20)
        {
            PlayerBar.Visibility = Visibility.Visible;
            AnimateHeight(PlayerBar, 0, _savedPlayerBarHeight, 140);
        }

        _fullscreenTimer.Stop();
        _fullscreenTimer.Start();
    }

    // ---------------------------------------------------------------
    // Mini player
    // ---------------------------------------------------------------

    private void OnMiniPlayerChanged(object? sender, bool mini)
    {
        ApplyMiniPlayer(mini);
    }

    private void ApplyMiniPlayer(bool mini)
    {
        if (mini)
        {
            if (_isFullscreen) _vm.ExitFullscreen();
            if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;

            _miniWasApplied = true;
            _miniBounds = new Rect(Left, Top, Width, Height);

            MinWidth = 520;
            MinHeight = 320;
            Width = 580;
            Height = 340;

            var work = SystemParameters.WorkArea;
            Left = work.Right - Width - 24;
            Top = work.Bottom - Height - 24;

            TitleBarLeftTools.Visibility = Visibility.Collapsed;
            TitleBarMiddle.Visibility = Visibility.Collapsed;
            RestoreMiniButton.Visibility = Visibility.Visible;
            PlayerLeftTools.Visibility = Visibility.Collapsed;
            PlayerRightTools.Visibility = Visibility.Collapsed;
            StatusBar.Visibility = Visibility.Collapsed;
            SidePanel.Visibility = Visibility.Collapsed;
            SidePanel.Width = 0;
            RefreshUpdateBannerVisibility();
            _vm.ShowToast(LocalizationService.Instance.T("Tryb mini playera — Ctrl+M przywraca pełne okno"), osd: false);
        }
        else
        {
            MinWidth = 900;
            MinHeight = 560;

            TitleBarLeftTools.Visibility = Visibility.Visible;
            TitleBarMiddle.Visibility = Visibility.Visible;
            RestoreMiniButton.Visibility = Visibility.Collapsed;
            PlayerLeftTools.Visibility = Visibility.Visible;
            PlayerRightTools.Visibility = Visibility.Visible;
            StatusBar.Visibility = Visibility.Visible;
            RefreshUpdateBannerVisibility();

            if (_miniWasApplied && _miniBounds.Width >= MinWidth && _miniBounds.Height >= MinHeight)
            {
                Left = _miniBounds.Left;
                Top = _miniBounds.Top;
                Width = _miniBounds.Width;
                Height = _miniBounds.Height;
            }
            else
            {
                Width = 1360;
                Height = 820;
                var work = SystemParameters.WorkArea;
                Left = work.Left + (work.Width - Width) / 2;
                Top = work.Top + (work.Height - Height) / 2;
            }

            _miniWasApplied = false;
            ApplySidePanel(_vm.IsSidePanelOpen, animate: true);
            ScheduleGeometrySave();
        }
    }

    // ---------------------------------------------------------------
    // Panel boczny
    // ---------------------------------------------------------------

    private void ApplySidePanel(bool open, bool animate)
    {
        if (_isFullscreen || _vm.IsMiniPlayer)
        {
            SidePanel.Visibility = Visibility.Collapsed;
            SidePanel.Width = 0;
            return;
        }

        const double target = 372;
        if (open)
        {
            SidePanel.Visibility = Visibility.Visible;
            if (animate)
            {
                AnimateWidth(SidePanel, Math.Max(0, SidePanel.ActualWidth), target, 180);
            }
            else
            {
                SidePanel.BeginAnimation(WidthProperty, null);
                SidePanel.Width = target;
            }
        }
        else if (animate)
        {
            AnimateWidth(SidePanel, Math.Max(1, SidePanel.ActualWidth), 0, 160, () =>
            {
                if (!_vm.IsSidePanelOpen || _vm.IsMiniPlayer || _isFullscreen)
                {
                    SidePanel.Visibility = Visibility.Collapsed;
                }
            });
        }
        else
        {
            SidePanel.BeginAnimation(WidthProperty, null);
            SidePanel.Width = 0;
            SidePanel.Visibility = Visibility.Collapsed;
        }
    }

    // ---------------------------------------------------------------
    // Gesty nad obrazem
    // ---------------------------------------------------------------

    private void OnVideoWheel(object? sender, VideoMouseWheelEventArgs e)
    {
        if (!VideoSurface.TryGetScreenBounds(out var bounds)) return;
        if (!VideoSurface.TryScreenToClient(e.ScreenPoint, out var client)) return;
        var viewport = new Size(bounds.Width, bounds.Height);
        _vm.ZoomAtCursor(e.Delta, client, viewport);
        if (_isFullscreen)
        {
            _fullscreenTimer.Stop();
            _fullscreenTimer.Start();
        }
    }

    private void OnVideoDragStart(object? sender, Point start)
    {
        if (!VideoSurface.TryGetScreenBounds(out var bounds)) return;
        _vm.BeginPan(new Size(bounds.Width, bounds.Height));
    }

    private void OnVideoDragMove(object? sender, PanEventArgs e)
    {
        if (!VideoSurface.TryGetScreenBounds(out var bounds)) return;
        _vm.PanBy(e.DeltaX, e.DeltaY, new Size(bounds.Width, bounds.Height));
    }

    private void OnVideoDragEnd(object? sender, EventArgs e)
    {
        _vm.SaveState();
    }

    // ---------------------------------------------------------------
    // Pasek tytułowy i przyciski okna
    // ---------------------------------------------------------------

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (FindAncestor<ButtonBase>(e.OriginalSource as DependencyObject) is not null) return;

        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }

        if (WindowState == WindowState.Maximized)
        {
            var position = e.GetPosition(this);
            var screenPoint = PointToScreen(position);
            var ratio = position.X / Math.Max(1, ActualWidth);
            WindowState = WindowState.Normal;
            Left = screenPoint.X - Width * ratio;
            Top = Math.Max(SystemParameters.VirtualScreenTop, screenPoint.Y - 20);
        }

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // DragMove może zgłosić błąd, gdy przycisk został już zwolniony.
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void MaximizeButton_Click(object sender, RoutedEventArgs e)
    {
        ToggleMaximize();
    }

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        UpdateMaximizeGlyph();
        if (WindowState != WindowState.Minimized)
        {
            ScheduleGeometrySave();
        }
    }

    private void UpdateMaximizeGlyph()
    {
        MaximizeGlyph.Text = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
        MaximizeGlyph.ToolTip = WindowState == WindowState.Maximized
            ? LocalizationService.Instance.T("Przywróć")
            : LocalizationService.Instance.T("Maksymalizuj");
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    // ---------------------------------------------------------------
    // Klawiatura, przewijanie, przeciąganie plików
    // ---------------------------------------------------------------

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBoxBase) return;

        // Gdy lista rozwijana ma fokus, strzałki i klawisze nawigacji zmieniają
        // wybór na liście (np. preset equalizera albo prędkość). Nie mogą wtedy
        // wywoływać globalnych skrótów głośności/przewijania.
        if (Keyboard.FocusedElement is ComboBox or ComboBoxItem &&
            e.Key is Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown)
        {
            return;
        }

        if (_vm.HandleKey(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers))
        {
            e.Handled = true;
        }
    }

    private void SeekSlider_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || !_vm.HasMedia) return;
        if (SeekSlider.Maximum <= SeekSlider.Minimum || SeekSlider.ActualWidth <= 0) return;

        var position = e.GetPosition(SeekSlider);
        var clickedThumb = FindAncestor<Thumb>(e.OriginalSource as DependencyObject) is not null;
        _seekGrabOffsetX = clickedThumb ? position.X - SeekValueToPixel(SeekSlider.Value) : 0;
        _seekPointerDown = true;
        _vm.BeginSeek();

        if (clickedThumb)
        {
            // Chwytamy kciuk bez skoku jego położenia.
            _lastScrubSeekUtc = DateTime.MinValue;
        }
        else
        {
            var target = SeekValueFromPixel(position.X);
            SeekSlider.Value = target;
            _lastScrubSeekUtc = DateTime.UtcNow;
            _ = _vm.ScrubSeekAsync(target, showOsd: true);
        }

        SeekSlider.CaptureMouse();
        e.Handled = true;
    }

    private void SeekSlider_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_seekPointerDown || e.ChangedButton != MouseButton.Left) return;
        var target = SeekValueFromPixel(e.GetPosition(SeekSlider).X - _seekGrabOffsetX);
        e.Handled = true;
        FinishSeekScrub(target);
    }

    private void SeekSlider_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_seekPointerDown) return;
        var target = SeekValueFromPixel(e.GetPosition(SeekSlider).X - _seekGrabOffsetX);
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            // Przycisk puszczony poza kontrolką (zgubione zdarzenie up) — kończymy przewijanie.
            FinishSeekScrub(target);
            return;
        }

        if (Math.Abs(SeekSlider.Value - target) > 0.0001)
        {
            SeekSlider.Value = target;
        }

        if ((DateTime.UtcNow - _lastScrubSeekUtc).TotalMilliseconds >= 110)
        {
            _lastScrubSeekUtc = DateTime.UtcNow;
            _ = _vm.ScrubSeekAsync(target, showOsd: false);
        }

        e.Handled = true;
    }

    private void FinishSeekScrub(double target)
    {
        _seekPointerDown = false;
        if (SeekSlider.IsMouseCaptured)
        {
            SeekSlider.ReleaseMouseCapture();
        }

        if (Math.Abs(SeekSlider.Value - target) > 0.0001)
        {
            SeekSlider.Value = target;
        }

        _ = _vm.EndSeekAsync();
    }

    private async void SeekSlider_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (!_seekPointerDown) return;
        _seekPointerDown = false;
        await _vm.EndSeekAsync();
    }

    private double SeekValueFromPixel(double pixelX)
    {
        var minimum = SeekSlider.Minimum;
        var maximum = SeekSlider.Maximum;
        if (maximum <= minimum) return minimum;

        var track = SeekSlider.Template?.FindName("PART_Track", SeekSlider) as Track;
        var thumbWidth = track?.Thumb?.ActualWidth ?? 14;
        var usable = Math.Max(1, SeekSlider.ActualWidth - thumbWidth);
        var ratio = Math.Clamp((pixelX - thumbWidth / 2) / usable, 0, 1);
        return minimum + ratio * (maximum - minimum);
    }

    private double SeekValueToPixel(double value)
    {
        var track = SeekSlider.Template?.FindName("PART_Track", SeekSlider) as Track;
        var thumbWidth = track?.Thumb?.ActualWidth ?? 14;
        var usable = Math.Max(1, SeekSlider.ActualWidth - thumbWidth);
        var range = Math.Max(0.0001, SeekSlider.Maximum - SeekSlider.Minimum);
        var ratio = Math.Clamp((value - SeekSlider.Minimum) / range, 0, 1);
        return thumbWidth / 2 + ratio * usable;
    }

    private async void PlaylistList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm.SelectedPlaylistItem is { } item)
        {
            await _vm.PlayPlaylistItemAsync(item);
        }
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return;

        var subtitles = paths.Where(p => File.Exists(p) && LumenPlayer.Core.Services.SupportedFormats.IsSubtitleFile(p)).ToList();
        var others = paths.Except(subtitles).ToList();

        if (others.Count > 0)
        {
            await _vm.AddPathsAsync(others, playFirst: !_vm.HasMedia, replace: false, expandFolders: true);
        }

        if (subtitles.Count > 0 && _vm.HasMedia)
        {
            foreach (var subtitle in subtitles)
            {
                await _vm.AddSubtitleFileAsync(subtitle);
            }
        }
    }

    private void ShowVolumeOsd()
    {
        VolumeOsdText.Text = _vm.Muted ? "Wyciszono" : _vm.VolumeText;
        VolumeOsdGlyph.Text = _vm.MuteGlyph;
        VolumeOsd.Visibility = Visibility.Visible;
        _volumeOsdTimer.Stop();
        _volumeOsdTimer.Start();
    }

    // ---------------------------------------------------------------
    // Animacje
    // ---------------------------------------------------------------

    private static void AnimateHeight(FrameworkElement element, double from, double to, int milliseconds, Action? completed = null)
    {
        if (double.IsNaN(from) || double.IsInfinity(from)) from = element.MaxHeight;
        if (double.IsNaN(from) || double.IsInfinity(from)) from = to;

        var animation = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.HoldEnd
        };

        animation.Completed += (_, _) =>
        {
            element.BeginAnimation(MaxHeightProperty, null);
            element.MaxHeight = to;
            completed?.Invoke();
        };

        element.BeginAnimation(MaxHeightProperty, animation);
    }

    private static void AnimateWidth(FrameworkElement element, double from, double to, int milliseconds, Action? completed = null)
    {
        var animation = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.HoldEnd
        };

        animation.Completed += (_, _) =>
        {
            element.BeginAnimation(WidthProperty, null);
            element.Width = to;
            completed?.Invoke();
        };

        element.BeginAnimation(WidthProperty, animation);
    }

    // ---------------------------------------------------------------
    // Zamknięcie
    // ---------------------------------------------------------------

    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_shutdownComplete) return;
        e.Cancel = true;
        if (_isClosing) return;
        _isClosing = true;

        try
        {
            _geometryTimer.Stop();
            _fullscreenTimer.Stop();
            _volumeOsdTimer.Stop();
            SaveGeometry();
            _mouseHook?.Dispose();
            _mouseHook = null;
            await _vm.ShutdownAsync();
            _services.SaveSettings();
        }
        catch (Exception ex)
        {
            _services.Logger.Warn($"Błąd podczas zamykania aplikacji: {ex.Message}");
        }
        finally
        {
            _shutdownComplete = true;
            Close();
        }
    }

    // ---------------------------------------------------------------
    // Pomocnicze
    // ---------------------------------------------------------------

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current is not null)
        {
            if (current is T match) return match;
            current = System.Windows.Media.VisualTreeHelper.GetParent(current);
        }

        return null;
    }
}
