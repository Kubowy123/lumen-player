using System.Diagnostics;
using LumenPlayer.Integration;

namespace LumenPlayer.Setup;

internal sealed class InstallerForm : Form
{
    private static readonly Color HeaderColor = Color.FromArgb(30, 24, 48);
    private static readonly Color AccentColor = Color.FromArgb(124, 99, 255);
    private static readonly Color TextColor = Color.FromArgb(34, 31, 45);
    private static readonly Color MutedColor = Color.FromArgb(112, 108, 124);
    private static readonly Color InfoColor = Color.FromArgb(244, 242, 255);

    private readonly Payload _payload;
    private readonly InstallerOptions _options;

    private readonly Panel _optionsPanel = new() { BackColor = Color.White };
    private readonly Panel _finishPanel = new() { BackColor = Color.White, Visible = false };
    private readonly Panel _bottomPanel = new() { BackColor = Color.White };
    private readonly TextBox _pathBox = new();
    private readonly CheckBox _desktopShortcut = new();
    private readonly CheckBox _startMenuShortcut = new();
    private readonly CheckBox _associations = new();
    private readonly Label _statusLabel = new();
    private readonly ProgressBar _progressBar = new();
    private readonly Button _installButton = new();
    private readonly Button _closeButton = new();
    private readonly Label _finishInfo = new();

    private bool _installing;
    private string? _installedExecutable;

    public InstallerForm(Payload payload, InstallerOptions options)
    {
        _payload = payload;
        _options = options;

        InitializeWindow();
        BuildHeader();
        BuildOptionsPanel();
        BuildBottomPanel();
        BuildFinishPanel();

        AcceptButton = _installButton;
    }

    private void InitializeWindow()
    {
        Text = ProductInfo.Name + " — instalator";
        ClientSize = new Size(660, 630);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 9F);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);

        try
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch
        {
            // Brak ikony nie jest błędem krytycznym.
        }
    }

    private void BuildHeader()
    {
        var header = new Panel { Bounds = new Rectangle(0, 0, ClientSize.Width, 104), BackColor = HeaderColor };
        var title = new Label
        {
            Text = ProductInfo.Name,
            Font = new Font("Segoe UI Semibold", 22F),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(26, 16)
        };
        var subtitle = new Label
        {
            Text = $"Instalator • wersja {ProductInfo.Version} • instalacja dla bieżącego użytkownika",
            Font = new Font("Segoe UI", 9.25F),
            ForeColor = Color.FromArgb(186, 180, 212),
            AutoSize = true,
            Location = new Point(28, 64)
        };
        var accent = new Panel { Bounds = new Rectangle(0, 101, ClientSize.Width, 3), BackColor = AccentColor };

        header.Controls.Add(title);
        header.Controls.Add(subtitle);
        header.Controls.Add(accent);
        Controls.Add(header);
    }

    private void BuildOptionsPanel()
    {
        _optionsPanel.Bounds = new Rectangle(0, 104, ClientSize.Width, 430);

        var pathLabel = new Label
        {
            Text = "Folder instalacji",
            Font = new Font("Segoe UI Semibold", 9.25F),
            ForeColor = TextColor,
            AutoSize = true,
            Location = new Point(26, 16)
        };

        _pathBox.Bounds = new Rectangle(26, 40, 460, 26);
        _pathBox.Text = _options.InstallDirectory;

        var browse = new Button
        {
            Text = "Przeglądaj…",
            Bounds = new Rectangle(494, 39, 120, 28)
        };
        browse.Click += OnBrowseClick;

        var group = new GroupBox
        {
            Text = "Skróty i skojarzenia",
            ForeColor = TextColor,
            Bounds = new Rectangle(26, 84, 588, 148)
        };

        ConfigureCheckBox(
            _desktopShortcut,
            "Skrót na pulpicie",
            new Point(16, 26),
            _options.CreateDesktopShortcut);
        ConfigureCheckBox(
            _startMenuShortcut,
            "Skrót w menu Start",
            new Point(16, 52),
            _options.CreateStartMenuShortcut);
        ConfigureCheckBox(
            _associations,
            "Zarejestruj jako odtwarzacz plików wideo i audio",
            new Point(16, 78),
            _options.RegisterAssociations);

        var associationNote = new Label
        {
            Text = "Dodaje Lumen Player do okna „Otwórz za pomocą” i do Ustawień → Aplikacje domyślne.",
            Font = new Font("Segoe UI", 8.25F),
            ForeColor = MutedColor,
            AutoSize = false,
            Bounds = new Rectangle(36, 102, 530, 34)
        };

        group.Controls.Add(_desktopShortcut);
        group.Controls.Add(_startMenuShortcut);
        group.Controls.Add(_associations);
        group.Controls.Add(associationNote);

        var info = new Panel
        {
            Bounds = new Rectangle(26, 250, 588, 96),
            BackColor = InfoColor,
            BorderStyle = BorderStyle.FixedSingle
        };
        var infoTitle = new Label
        {
            Text = "Miniatury plików",
            Font = new Font("Segoe UI Semibold", 9F),
            ForeColor = TextColor,
            AutoSize = true,
            Location = new Point(12, 8)
        };
        var infoText = new Label
        {
            Text = "Gdy Lumen Player będzie domyślnym odtwarzaczem, pliki .mp4, .mkv i inne " +
                   "pokażą w Eksploratorze klatkę z filmu (podgląd) zamiast ikony aplikacji.",
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = Color.FromArgb(78, 72, 96),
            AutoSize = false,
            Bounds = new Rectangle(12, 30, 558, 56)
        };
        info.Controls.Add(infoTitle);
        info.Controls.Add(infoText);

        _statusLabel.Text = "Gotowe do instalacji.";
        _statusLabel.Font = new Font("Segoe UI", 8.75F);
        _statusLabel.ForeColor = MutedColor;
        _statusLabel.AutoSize = false;
        _statusLabel.Bounds = new Rectangle(26, 358, 588, 18);

        _progressBar.Bounds = new Rectangle(26, 380, 588, 8);
        _progressBar.Style = ProgressBarStyle.Continuous;
        _progressBar.Minimum = 0;
        _progressBar.Maximum = 100;

        _optionsPanel.Controls.Add(pathLabel);
        _optionsPanel.Controls.Add(_pathBox);
        _optionsPanel.Controls.Add(browse);
        _optionsPanel.Controls.Add(group);
        _optionsPanel.Controls.Add(info);
        _optionsPanel.Controls.Add(_statusLabel);
        _optionsPanel.Controls.Add(_progressBar);

        Controls.Add(_optionsPanel);
    }

    private void BuildBottomPanel()
    {
        _bottomPanel.Bounds = new Rectangle(0, 534, ClientSize.Width, 96);

        _closeButton.Text = "Zamknij";
        _closeButton.Bounds = new Rectangle(368, 42, 108, 38);
        _closeButton.Click += (_, _) => Close();

        _installButton.Text = "Zainstaluj";
        _installButton.Bounds = new Rectangle(486, 42, 148, 38);
        _installButton.Font = new Font("Segoe UI Semibold", 10F);
        _installButton.BackColor = AccentColor;
        _installButton.ForeColor = Color.White;
        _installButton.FlatStyle = FlatStyle.Flat;
        _installButton.FlatAppearance.BorderSize = 0;
        _installButton.Click += OnInstallClick;

        var hint = new Label
        {
            Text = "Instalacja nie wymaga uprawnień administratora. Ustawienia i modele zostaną zapisane w profilu użytkownika.",
            Font = new Font("Segoe UI", 8F),
            ForeColor = MutedColor,
            AutoSize = false,
            Bounds = new Rectangle(26, 54, 330, 32)
        };

        _bottomPanel.Controls.Add(hint);
        _bottomPanel.Controls.Add(_closeButton);
        _bottomPanel.Controls.Add(_installButton);
        Controls.Add(_bottomPanel);
    }

    private void BuildFinishPanel()
    {
        _finishPanel.Bounds = new Rectangle(0, 104, ClientSize.Width, ClientSize.Height - 104);

        var check = new Label
        {
            Text = "✓",
            Font = new Font("Segoe UI", 34F, FontStyle.Bold),
            ForeColor = Color.FromArgb(44, 150, 82),
            AutoSize = true,
            Location = new Point(26, 12)
        };
        var title = new Label
        {
            Text = "Gotowe!",
            Font = new Font("Segoe UI Semibold", 20F),
            ForeColor = TextColor,
            AutoSize = true,
            Location = new Point(84, 28)
        };
        var lead = new Label
        {
            Text = "Lumen Player został zainstalowany.",
            Font = new Font("Segoe UI", 10F),
            ForeColor = TextColor,
            AutoSize = true,
            Location = new Point(28, 92)
        };

        _finishInfo.Font = new Font("Segoe UI", 9F);
        _finishInfo.ForeColor = Color.FromArgb(78, 72, 96);
        _finishInfo.AutoSize = false;
        _finishInfo.Bounds = new Rectangle(28, 120, 590, 140);

        var thumbnailNote = new Label
        {
            Text = "Miniatury .mp4, .mkv itp. pojawią się w Eksploratorze po ustawieniu " +
                   "Lumen Player jako domyślnego odtwarzacza.",
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = MutedColor,
            AutoSize = false,
            Bounds = new Rectangle(28, 266, 590, 36)
        };

        var launch = new Button
        {
            Text = "Uruchom Lumen Player",
            Bounds = new Rectangle(28, 320, 190, 40)
        };
        launch.Click += OnLaunchClick;

        var defaults = new Button
        {
            Text = "Ustaw domyślne aplikacje",
            Bounds = new Rectangle(228, 320, 230, 40)
        };
        defaults.Click += (_, _) => ShellNotifications.OpenDefaultAppsSettings();

        var done = new Button
        {
            Text = "Zakończ",
            Bounds = new Rectangle(490, 320, 128, 40),
            Font = new Font("Segoe UI Semibold", 9.5F)
        };
        done.Click += (_, _) => Close();

        _finishPanel.Controls.Add(check);
        _finishPanel.Controls.Add(title);
        _finishPanel.Controls.Add(lead);
        _finishPanel.Controls.Add(_finishInfo);
        _finishPanel.Controls.Add(thumbnailNote);
        _finishPanel.Controls.Add(launch);
        _finishPanel.Controls.Add(defaults);
        _finishPanel.Controls.Add(done);

        Controls.Add(_finishPanel);
    }

    private void ConfigureCheckBox(CheckBox checkBox, string text, Point location, bool isChecked)
    {
        checkBox.Text = text;
        checkBox.AutoSize = true;
        checkBox.Location = location;
        checkBox.Checked = isChecked;
        checkBox.ForeColor = TextColor;
    }

    private void OnBrowseClick(object? sender, EventArgs e)
    {
        var current = _pathBox.Text.Trim();
        using var dialog = new FolderBrowserDialog
        {
            Description = "Wybierz folder instalacji Lumen Player",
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
            _progressBar.Value = Math.Clamp(value.Percent, _progressBar.Minimum, _progressBar.Maximum);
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
            _statusLabel.Text = "Instalacja nie powiodła się.";
            _progressBar.Value = 0;
            ShowError(ex.Message + Environment.NewLine + Environment.NewLine +
                      "Szczegóły zapisano w: " + SetupLog.LogPath);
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
                       "W wybranym folderze znajduje się już Lumen Player." + Environment.NewLine +
                       "Zaktualizować instalację? Wszystkie pliki w tym folderze zostaną zastąpione.",
                       "Lumen Player — aktualizacja",
                       MessageBoxButtons.YesNo,
                       MessageBoxIcon.Question,
                       MessageBoxDefaultButton.Button1) == DialogResult.Yes;
        }

        ShowError(
            "Wybrany folder nie jest pusty i nie zawiera rozpoznanej instalacji Lumen Player." +
            Environment.NewLine + Environment.NewLine +
            "Dla bezpieczeństwa instalator nie usunie znajdujących się tam plików. " +
            "Wybierz pusty folder albo folder poprzedniej instalacji Lumen Player.");
        return false;
    }

    private void ShowFinish(InstallResult result)
    {
        // Instalacja zakończona — odblokuj zamykanie okna (X i „Zakończ”).
        SetInstalling(false);
        _installedExecutable = result.ExecutablePath;
        _finishInfo.Text =
            "Lokalizacja: " + result.InstallDirectory + Environment.NewLine + Environment.NewLine +
            "Aby pliki .mp4, .mkv i inne miały w Eksploratorze miniaturę (podgląd) zamiast ikony " +
            "aplikacji, ustaw Lumen Player jako domyślny odtwarzacz. Przycisk „Ustaw domyślne aplikacje” " +
            "otworzy odpowiednią stronę Ustawień Windows.";

        _optionsPanel.Visible = false;
        _bottomPanel.Visible = false;
        _finishPanel.Visible = true;
        _finishPanel.BringToFront();
    }

    private void OnLaunchClick(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_installedExecutable) || !File.Exists(_installedExecutable))
        {
            ShowError("Nie znaleziono pliku LumenPlayer.exe. Uruchom instalator ponownie.");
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
            ShowError("Nie można uruchomić Lumen Player: " + ex.Message);
        }
    }

    private void SetInstalling(bool installing)
    {
        _installing = installing;
        _installButton.Enabled = !installing;
        _installButton.Text = installing ? "Instaluję…" : "Zainstaluj";
        _closeButton.Enabled = !installing;
        _pathBox.Enabled = !installing;
        _desktopShortcut.Enabled = !installing;
        _startMenuShortcut.Enabled = !installing;
        _associations.Enabled = !installing;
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
        MessageBox.Show(this, message, "Lumen Player — instalator", MessageBoxButtons.OK, MessageBoxIcon.Error);
}
