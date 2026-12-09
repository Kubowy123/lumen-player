using System.Diagnostics;
using LumenPlayer.Integration;

namespace LumenPlayer.Setup;

internal sealed class InstallerForm : Form
{
    private readonly Payload _payload;
    private readonly InstallerOptions _options;

    private readonly Panel _headerPanel = new();
    private readonly Panel _optionsPanel = new();
    private readonly Panel _bottomPanel = new();
    private readonly Panel _finishPanel = new() { Visible = false };
    private readonly Panel _accentBar = new();

    private readonly Label _titleLabel = new();
    private readonly Label _subtitleLabel = new();
    private readonly Label _pathLabel = new();
    private readonly LumenCard _pathCard = new();
    private readonly TextBox _pathBox = new();
    private readonly LumenButton _browseButton = new();
    private readonly LumenCard _groupCard = new();
    private readonly Label _groupLabel = new();
    private readonly LumenCheckBox _desktopShortcut = new();
    private readonly LumenCheckBox _startMenuShortcut = new();
    private readonly LumenCheckBox _associations = new();
    private readonly Label _associationNote = new();
    private readonly LumenCard _infoCard = new();
    private readonly Label _infoTitle = new();
    private readonly Label _infoText = new();
    private readonly Label _statusLabel = new();
    private readonly LumenProgressBar _progressBar = new();
    private readonly LumenButton _installButton = new();
    private readonly LumenButton _closeButton = new();
    private readonly LumenButton _langPolish = new();
    private readonly LumenButton _langEnglish = new();
    private readonly Label _hint = new();

    private readonly LumenBadge _badge = new();
    private readonly Label _finishTitle = new();
    private readonly Label _finishLead = new();
    private readonly Label _finishInfo = new();
    private readonly Label _thumbnailNote = new();
    private readonly LumenButton _launchButton = new();
    private readonly LumenButton _defaultsButton = new();
    private readonly LumenButton _doneButton = new();
    private readonly ToolTip _toolTip = new();

    private bool _installing;
    private string? _installedExecutable;
    private InstallResult? _result;

    public InstallerForm(Payload payload, InstallerOptions options)
    {
        _payload = payload;
        _options = options;

        InitializeWindow();
        BuildHeader();
        BuildOptionsPanel();
        BuildBottomPanel();
        BuildFinishPanel();

        ApplyLanguage();
        AcceptButton = _installButton;
        CancelButton = _closeButton;
    }

    private void InitializeWindow()
    {
        ClientSize = new Size(680, 660);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = LumenTheme.Background;
        ForeColor = LumenTheme.Text;
        Font = new Font("Segoe UI", 9F);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        DoubleBuffered = true;

        try
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch
        {
            // Brak ikony nie jest błędem krytycznym.
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        WindowChrome.ApplyDarkTitleBar(this);
    }

    private void BuildHeader()
    {
        _headerPanel.Bounds = new Rectangle(0, 0, ClientSize.Width, 112);
        _headerPanel.BackColor = LumenTheme.Elevated;

        var icon = new PictureBox
        {
            Bounds = new Rectangle(24, 24, 44, 44),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = LumenTheme.Elevated
        };
        try
        {
            using var appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (appIcon is not null)
            {
                using var large = new Icon(appIcon, new Size(44, 44));
                icon.Image = large.ToBitmap();
            }
        }
        catch
        {
            // Brak ikony nie jest błędem krytycznym.
        }

        _titleLabel.Text = ProductInfo.Name;
        _titleLabel.Font = new Font("Segoe UI Semibold", 22F);
        _titleLabel.ForeColor = LumenTheme.Text;
        _titleLabel.AutoSize = true;
        _titleLabel.Location = new Point(82, 16);
        _titleLabel.BackColor = LumenTheme.Elevated;

        _subtitleLabel.Font = new Font("Segoe UI", 9.25F);
        _subtitleLabel.ForeColor = LumenTheme.TextMuted;
        _subtitleLabel.AutoSize = true;
        _subtitleLabel.Location = new Point(84, 62);
        _subtitleLabel.BackColor = LumenTheme.Elevated;

        ConfigureLanguageButton(_langPolish, new Rectangle(548, 36, 50, 30));
        ConfigureLanguageButton(_langEnglish, new Rectangle(602, 36, 50, 30));
        _langPolish.Text = "PL";
        _langEnglish.Text = "EN";
        _langPolish.AccessibleName = "Polski";
        _langEnglish.AccessibleName = "English";
        _langPolish.Click += (_, _) => SetLanguage(SetupLanguage.Polish);
        _langEnglish.Click += (_, _) => SetLanguage(SetupLanguage.English);

        _accentBar.Bounds = new Rectangle(0, 109, ClientSize.Width, 3);
        _accentBar.BackColor = LumenTheme.Accent;

        _headerPanel.Controls.Add(icon);
        _headerPanel.Controls.Add(_titleLabel);
        _headerPanel.Controls.Add(_subtitleLabel);
        _headerPanel.Controls.Add(_langPolish);
        _headerPanel.Controls.Add(_langEnglish);
        _headerPanel.Controls.Add(_accentBar);
        Controls.Add(_headerPanel);
    }

    private static void ConfigureLanguageButton(LumenButton button, Rectangle bounds)
    {
        button.Bounds = bounds;
        button.CornerRadius = 8;
        button.Font = new Font("Segoe UI Semibold", 8.75F);
    }

    private void BuildOptionsPanel()
    {
        _optionsPanel.Bounds = new Rectangle(0, 112, ClientSize.Width, 464);
        _optionsPanel.BackColor = LumenTheme.Background;

        _pathLabel.Font = new Font("Segoe UI Semibold", 9.25F);
        _pathLabel.ForeColor = LumenTheme.Text;
        _pathLabel.AutoSize = true;
        _pathLabel.Location = new Point(30, 22);
        _pathLabel.BackColor = LumenTheme.Background;

        _pathCard.Bounds = new Rectangle(30, 48, 486, 36);
        _pathCard.FillColor = LumenTheme.Surface;
        _pathCard.BorderColor = LumenTheme.BorderStrong;
        _pathCard.CornerRadius = 9;

        _pathBox.BorderStyle = BorderStyle.None;
        _pathBox.BackColor = LumenTheme.Surface;
        _pathBox.ForeColor = LumenTheme.Text;
        _pathBox.Font = new Font("Segoe UI", 9.75F);
        _pathBox.Bounds = new Rectangle(12, 8, 462, 22);
        _pathBox.Text = _options.InstallDirectory;
        _pathCard.Controls.Add(_pathBox);

        _browseButton.Bounds = new Rectangle(526, 48, 124, 36);
        _browseButton.Primary = false;
        _browseButton.CornerRadius = 9;
        _browseButton.Font = new Font("Segoe UI Semibold", 9F);
        _browseButton.Click += OnBrowseClick;

        _groupCard.Bounds = new Rectangle(30, 104, 620, 164);
        _groupCard.FillColor = LumenTheme.Surface;
        _groupCard.BorderColor = LumenTheme.Border;
        _groupCard.CornerRadius = 12;

        _groupLabel.Font = new Font("Segoe UI Semibold", 9.25F);
        _groupLabel.ForeColor = LumenTheme.Text;
        _groupLabel.AutoSize = true;
        _groupLabel.Location = new Point(16, 12);
        _groupLabel.BackColor = LumenTheme.Surface;

        ConfigureCheckBox(_desktopShortcut, new Rectangle(18, 42, 580, 24), _options.CreateDesktopShortcut);
        ConfigureCheckBox(_startMenuShortcut, new Rectangle(18, 70, 580, 24), _options.CreateStartMenuShortcut);
        ConfigureCheckBox(_associations, new Rectangle(18, 98, 580, 24), _options.RegisterAssociations);

        _associationNote.Font = new Font("Segoe UI", 8.25F);
        _associationNote.ForeColor = LumenTheme.TextMuted;
        _associationNote.AutoSize = false;
        _associationNote.Bounds = new Rectangle(34, 128, 568, 28);
        _associationNote.BackColor = LumenTheme.Surface;

        _groupCard.Controls.Add(_groupLabel);
        _groupCard.Controls.Add(_desktopShortcut);
        _groupCard.Controls.Add(_startMenuShortcut);
        _groupCard.Controls.Add(_associations);
        _groupCard.Controls.Add(_associationNote);

        _infoCard.Bounds = new Rectangle(30, 284, 620, 104);
        _infoCard.FillColor = LumenTheme.AccentSoft;
        _infoCard.BorderColor = LumenTheme.AccentBorder;
        _infoCard.CornerRadius = 12;

        _infoTitle.Font = new Font("Segoe UI Semibold", 9F);
        _infoTitle.ForeColor = LumenTheme.Text;
        _infoTitle.AutoSize = true;
        _infoTitle.Location = new Point(16, 12);
        _infoTitle.BackColor = LumenTheme.AccentSoft;

        _infoText.Font = new Font("Segoe UI", 8.5F);
        _infoText.ForeColor = LumenTheme.TextMuted;
        _infoText.AutoSize = false;
        _infoText.Bounds = new Rectangle(16, 36, 588, 58);
        _infoText.BackColor = LumenTheme.AccentSoft;

        _infoCard.Controls.Add(_infoTitle);
        _infoCard.Controls.Add(_infoText);

        _statusLabel.Font = new Font("Segoe UI", 8.75F);
        _statusLabel.ForeColor = LumenTheme.TextMuted;
        _statusLabel.AutoSize = false;
        _statusLabel.Bounds = new Rectangle(30, 410, 620, 20);
        _statusLabel.BackColor = LumenTheme.Background;

        _progressBar.Bounds = new Rectangle(30, 438, 620, 8);

        _optionsPanel.Controls.Add(_pathLabel);
        _optionsPanel.Controls.Add(_pathCard);
        _optionsPanel.Controls.Add(_browseButton);
        _optionsPanel.Controls.Add(_groupCard);
        _optionsPanel.Controls.Add(_infoCard);
        _optionsPanel.Controls.Add(_statusLabel);
        _optionsPanel.Controls.Add(_progressBar);

        Controls.Add(_optionsPanel);
    }

    private void BuildBottomPanel()
    {
        _bottomPanel.Bounds = new Rectangle(0, 576, ClientSize.Width, 84);
        _bottomPanel.BackColor = LumenTheme.Background;

        _hint.Font = new Font("Segoe UI", 8F);
        _hint.ForeColor = LumenTheme.TextDim;
        _hint.AutoSize = false;
        _hint.Bounds = new Rectangle(30, 24, 330, 38);
        _hint.BackColor = LumenTheme.Background;

        _closeButton.Bounds = new Rectangle(382, 22, 112, 40);
        _closeButton.Primary = false;
        _closeButton.CornerRadius = 10;
        _closeButton.Click += (_, _) => Close();

        _installButton.Bounds = new Rectangle(506, 22, 144, 40);
        _installButton.Primary = true;
        _installButton.CornerRadius = 10;
        _installButton.Font = new Font("Segoe UI Semibold", 10F);
        _installButton.Click += OnInstallClick;

        _bottomPanel.Controls.Add(_hint);
        _bottomPanel.Controls.Add(_closeButton);
        _bottomPanel.Controls.Add(_installButton);
        Controls.Add(_bottomPanel);
    }

    private void BuildFinishPanel()
    {
        _finishPanel.Bounds = new Rectangle(0, 112, ClientSize.Width, ClientSize.Height - 112);
        _finishPanel.BackColor = LumenTheme.Background;

        _badge.Bounds = new Rectangle(30, 24, 48, 48);

        _finishTitle.Font = new Font("Segoe UI Semibold", 20F);
        _finishTitle.ForeColor = LumenTheme.Text;
        _finishTitle.AutoSize = true;
        _finishTitle.Location = new Point(96, 28);
        _finishTitle.BackColor = LumenTheme.Background;

        _finishLead.Font = new Font("Segoe UI", 10F);
        _finishLead.ForeColor = LumenTheme.Text;
        _finishLead.AutoSize = true;
        _finishLead.Location = new Point(32, 96);
        _finishLead.BackColor = LumenTheme.Background;

        _finishInfo.Font = new Font("Segoe UI", 9F);
        _finishInfo.ForeColor = LumenTheme.TextMuted;
        _finishInfo.AutoSize = false;
        _finishInfo.Bounds = new Rectangle(32, 126, 616, 140);
        _finishInfo.BackColor = LumenTheme.Background;

        _thumbnailNote.Font = new Font("Segoe UI", 8.5F);
        _thumbnailNote.ForeColor = LumenTheme.TextDim;
        _thumbnailNote.AutoSize = false;
        _thumbnailNote.Bounds = new Rectangle(32, 276, 616, 40);
        _thumbnailNote.BackColor = LumenTheme.Background;

        var separator = new Panel
        {
            Bounds = new Rectangle(30, 444, 620, 1),
            BackColor = LumenTheme.Border
        };

        _launchButton.Bounds = new Rectangle(32, 470, 196, 42);
        _launchButton.Primary = true;
        _launchButton.CornerRadius = 10;
        _launchButton.Click += OnLaunchClick;

        _defaultsButton.Bounds = new Rectangle(240, 470, 232, 42);
        _defaultsButton.Primary = false;
        _defaultsButton.CornerRadius = 10;
        _defaultsButton.Click += (_, _) => ShellNotifications.OpenDefaultAppsSettings();

        _doneButton.Bounds = new Rectangle(484, 470, 164, 42);
        _doneButton.Primary = false;
        _doneButton.CornerRadius = 10;
        _doneButton.Click += (_, _) => Close();

        _finishPanel.Controls.Add(_badge);
        _finishPanel.Controls.Add(_finishTitle);
        _finishPanel.Controls.Add(_finishLead);
        _finishPanel.Controls.Add(_finishInfo);
        _finishPanel.Controls.Add(_thumbnailNote);
        _finishPanel.Controls.Add(separator);
        _finishPanel.Controls.Add(_launchButton);
        _finishPanel.Controls.Add(_defaultsButton);
        _finishPanel.Controls.Add(_doneButton);

        Controls.Add(_finishPanel);
    }

    private static void ConfigureCheckBox(LumenCheckBox checkBox, Rectangle bounds, bool isChecked)
    {
        checkBox.Bounds = bounds;
        checkBox.Checked = isChecked;
        checkBox.BackColor = LumenTheme.Surface;
    }

    private void SetLanguage(SetupLanguage language)
    {
        if (SetupText.Language == language)
        {
            return;
        }

        SetupText.Language = language;
        ApplyLanguage();
    }

    private void ApplyLanguage()
    {
        Text = ProductInfo.Name + SetupText.T(" — instalator", " — installer");

        _subtitleLabel.Text = SetupText.T(
            $"Instalator • wersja {ProductInfo.Version} • instalacja dla bieżącego użytkownika",
            $"Installer • version {ProductInfo.Version} • installs for the current user");

        _langPolish.Primary = SetupText.Language == SetupLanguage.Polish;
        _langEnglish.Primary = SetupText.Language == SetupLanguage.English;
        _langPolish.Invalidate();
        _langEnglish.Invalidate();
        _toolTip.SetToolTip(_langPolish, SetupText.T("Język instalatora", "Installer language"));
        _toolTip.SetToolTip(_langEnglish, SetupText.T("Język instalatora", "Installer language"));

        _pathLabel.Text = SetupText.T("Folder instalacji", "Installation folder");
        _browseButton.Text = SetupText.T("Przeglądaj…", "Browse…");
        _groupLabel.Text = SetupText.T("Skróty i skojarzenia", "Shortcuts and associations");
        _desktopShortcut.Text = SetupText.T("Skrót na pulpicie", "Desktop shortcut");
        _startMenuShortcut.Text = SetupText.T("Skrót w menu Start", "Start menu shortcut");
        _associations.Text = SetupText.T(
            "Zarejestruj jako odtwarzacz plików wideo i audio",
            "Register as a video and audio player");
        _associationNote.Text = SetupText.T(
            $"Dodaje {ProductInfo.Name} do okna „Otwórz za pomocą” i do Ustawień → Aplikacje domyślne.",
            $"Adds {ProductInfo.Name} to “Open with” and to Settings → Default apps.");

        _infoTitle.Text = SetupText.T("Miniatury plików", "File thumbnails");
        _infoText.Text = SetupText.T(
            $"Gdy {ProductInfo.Name} będzie domyślnym odtwarzaczem, pliki .mp4, .mkv i inne " +
            "pokażą w Eksploratorze klatkę z filmu (podgląd) zamiast ikony aplikacji.",
            $"When {ProductInfo.Name} is your default player, .mp4, .mkv and other files " +
            "show a video frame (preview) in File Explorer instead of the app icon.");

        _hint.Text = SetupText.T(
            "Instalacja nie wymaga uprawnień administratora. " +
            "Ustawienia i modele zostaną zapisane w profilu użytkownika.",
            "Installation requires no administrator rights. " +
            "Settings and models are stored in your user profile.");

        _closeButton.Text = SetupText.T("Zamknij", "Close");
        _installButton.Text = _installing
            ? SetupText.T("Instaluję…", "Installing…")
            : SetupText.T("Zainstaluj", "Install");

        _statusLabel.Text = _result is not null
            ? SetupText.T("Instalacja zakończona.", "Installation complete.")
            : SetupText.T("Gotowe do instalacji.", "Ready to install.");

        _finishTitle.Text = SetupText.T("Gotowe!", "Done!");
        _finishLead.Text = SetupText.T(
            $"{ProductInfo.Name} został zainstalowany.",
            $"{ProductInfo.Name} has been installed.");
        _thumbnailNote.Text = SetupText.T(
            $"Miniatury .mp4, .mkv itp. pojawią się w Eksploratorze po ustawieniu {ProductInfo.Name} " +
            "jako domyślnego odtwarzacza.",
            $"Thumbnails for .mp4, .mkv and other files appear in File Explorer after you set " +
            $"{ProductInfo.Name} as your default player.");
        _launchButton.Text = SetupText.T($"Uruchom {ProductInfo.Name}", $"Launch {ProductInfo.Name}");
        _defaultsButton.Text = SetupText.T("Ustaw domyślne aplikacje", "Set default apps");
        _doneButton.Text = SetupText.T("Zakończ", "Finish");

        UpdateFinishInfo();
    }

    private void UpdateFinishInfo()
    {
        if (_result is null)
        {
            _finishInfo.Text = string.Empty;
            return;
        }

        _finishInfo.Text = SetupText.T(
            "Lokalizacja: " + _result.InstallDirectory + Environment.NewLine + Environment.NewLine +
            "Aby pliki .mp4, .mkv i inne miały w Eksploratorze miniaturę (podgląd) zamiast ikony " +
            "aplikacji, ustaw Lumen Player jako domyślny odtwarzacz. Przycisk „Ustaw domyślne aplikacje” " +
            "otworzy odpowiednią stronę Ustawień Windows.",
            "Location: " + _result.InstallDirectory + Environment.NewLine + Environment.NewLine +
            "To show a thumbnail (preview) for .mp4, .mkv and other files in File Explorer instead of " +
            "the app icon, set Lumen Player as your default player. The “Set default apps” button " +
            "opens the relevant Windows Settings page.");
    }

    private void OnBrowseClick(object? sender, EventArgs e)
    {
        var current = _pathBox.Text.Trim();
        using var dialog = new FolderBrowserDialog
        {
            Description = SetupText.T(
                $"Wybierz folder instalacji {ProductInfo.Name}",
                $"Choose the {ProductInfo.Name} installation folder"),
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
            SelectedPath = Directory.Exists(current)
                ? current
                : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _pathBox.Text = dialog.SelectedPath;
        }
    }

    private async void OnInstallClick(object? sender, EventArgs e)
    {
        if (_installing)
        {
            return;
        }

        string directory;
        try
        {
            directory = InstallEngine.ValidateInstallDirectory(_pathBox.Text);
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            return;
        }

        _pathBox.Text = directory;

        if (!ConfirmTargetDirectory(directory))
        {
            return;
        }

        try
        {
            InstallEngine.EnsureApplicationNotRunning();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            return;
        }

        _options.SetInstallDirectory(directory);
        _options.SetShortcuts(_desktopShortcut.Checked, _startMenuShortcut.Checked);
        _options.SetAssociations(_associations.Checked);
        _options.SetLaunchAfterInstall(false);

        SetInstalling(true);
        var progress = new Progress<InstallProgress>(value =>
        {
            _statusLabel.Text = value.Status;
            _progressBar.Value = Math.Clamp(value.Percent, 0, _progressBar.Maximum);
        });

        try
        {
            var result = await Task.Run(() => InstallEngine.Install(_payload, _options, progress));
            _installedExecutable = result.ExecutablePath;
            ShowFinish(result);
        }
        catch (Exception ex)
        {
            SetupLog.Write("Błąd instalacji: " + ex);
            _statusLabel.Text = SetupText.T("Instalacja nie powiodła się.", "Installation failed.");
            _progressBar.Value = 0;
            ShowError(ex.Message + Environment.NewLine + Environment.NewLine +
                      SetupText.T("Szczegóły zapisano w: ", "Details were saved to: ") + SetupLog.LogPath);
            SetInstalling(false);
        }
    }

    private bool ConfirmTargetDirectory(string directory)
    {
        if (!Directory.Exists(directory) ||
            !Directory.EnumerateFileSystemEntries(directory).Any())
        {
            return true;
        }

        if (InstallEngine.IsExistingInstallation(directory))
        {
            return MessageBox.Show(
                       this,
                       SetupText.T(
                           "W wybranym folderze znajduje się już Lumen Player." + Environment.NewLine +
                           "Zaktualizować instalację? Wszystkie pliki w tym folderze zostaną zastąpione.",
                           "Lumen Player is already installed in the selected folder." + Environment.NewLine +
                           "Update the installation? All files in this folder will be replaced."),
                       SetupText.T("Lumen Player — aktualizacja", "Lumen Player — update"),
                       MessageBoxButtons.YesNo,
                       MessageBoxIcon.Question,
                       MessageBoxDefaultButton.Button1) == DialogResult.Yes;
        }

        ShowError(SetupText.T(
            "Wybrany folder nie jest pusty i nie zawiera rozpoznanej instalacji Lumen Player." +
            Environment.NewLine + Environment.NewLine +
            "Dla bezpieczeństwa instalator nie usunie znajdujących się tam plików. " +
            "Wybierz pusty folder albo folder poprzedniej instalacji Lumen Player.",
            "The selected folder is not empty and does not contain a recognized Lumen Player installation." +
            Environment.NewLine + Environment.NewLine +
            "For safety, the installer will not delete the files there. " +
            "Choose an empty folder or the folder of a previous Lumen Player installation."));
        return false;
    }

    private void ShowFinish(InstallResult result)
    {
        SetInstalling(false);
        _result = result;
        UpdateFinishInfo();

        _optionsPanel.Visible = false;
        _bottomPanel.Visible = false;
        _finishPanel.Visible = true;
        _finishPanel.BringToFront();
        AcceptButton = _doneButton;
        CancelButton = _doneButton;
        _doneButton.Focus();
    }

    private void OnLaunchClick(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_installedExecutable) || !File.Exists(_installedExecutable))
        {
            ShowError(SetupText.T(
                "Nie znaleziono pliku LumenPlayer.exe. Uruchom instalator ponownie.",
                "LumenPlayer.exe was not found. Run the installer again."));
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(_installedExecutable)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(_installedExecutable)
            });
        }
        catch (Exception ex)
        {
            ShowError(SetupText.T("Nie można uruchomić Lumen Player: ", "Cannot launch Lumen Player: ") +
                      ex.Message);
        }
    }

    private void SetInstalling(bool installing)
    {
        _installing = installing;
        _installButton.Enabled = !installing;
        _installButton.Text = installing
            ? SetupText.T("Instaluję…", "Installing…")
            : SetupText.T("Zainstaluj", "Install");
        _closeButton.Enabled = !installing;
        _browseButton.Enabled = !installing;
        _pathBox.Enabled = !installing;
        _desktopShortcut.Enabled = !installing;
        _startMenuShortcut.Enabled = !installing;
        _associations.Enabled = !installing;
        _langPolish.Enabled = !installing;
        _langEnglish.Enabled = !installing;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_installing)
        {
            e.Cancel = true;
            return;
        }

        base.OnFormClosing(e);
    }

    private void ShowError(string message) =>
        MessageBox.Show(
            this,
            message,
            ProductInfo.Name + SetupText.T(" — instalator", " — installer"),
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
}
