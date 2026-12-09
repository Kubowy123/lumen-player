using LumenPlayer.Integration;

namespace LumenPlayer.Setup;

internal static class Program
{
    private const string MutexName = @"Local\LumenPlayerSetup";

    [STAThread]
    private static int Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        LumenTheme.Load();

        var options = InstallerOptions.Parse(args);
        if (options.ShowHelp)
        {
            MessageBox.Show(BuildHelpText(), DialogTitle,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }

        if (!string.IsNullOrEmpty(options.Error))
        {
            SetupLog.Write(options.Error);
            if (!options.Silent)
            {
                MessageBox.Show(options.Error, DialogTitle,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            return 2;
        }

        using var mutex = new Mutex(true, MutexName, out var createdNew);
        if (!createdNew)
        {
            if (!options.Silent)
            {
                MessageBox.Show(
                    SetupText.T(
                        "Instalator Lumen Player jest już uruchomiony.",
                        "The Lumen Player installer is already running."),
                    DialogTitle,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }

            return 3;
        }

        using var payload = Payload.TryOpen(out var payloadError);
        if (payload is null)
        {
            SetupLog.Write(payloadError);
            if (!options.Silent)
            {
                MessageBox.Show(payloadError, DialogTitle,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            return 4;
        }

        if (options.Silent)
        {
            return RunSilent(payload, options);
        }

        Application.Run(new InstallerForm(payload, options));
        return Environment.ExitCode;
    }

    private static string DialogTitle =>
        ProductInfo.Name + SetupText.T(" — instalator", " — installer");

    private static string BuildHelpText() => SetupText.T(
        "Lumen Player — instalator\n\n" +
        "Użycie:\n" +
        "  LumenPlayer-Setup.exe [opcje]\n\n" +
        "Opcje:\n" +
        "  /S, --silent              instalacja bez okna (dla skryptów)\n" +
        "  /DIR=ŚCIEŻKA              własny folder instalacji\n" +
        "  --no-desktop-shortcut     bez skrótu na pulpicie\n" +
        "  --no-start-menu-shortcut  bez skrótu w menu Start\n" +
        "  --no-associations         bez rejestrowania skojarzeń plików\n" +
        "  --launch                  uruchom aplikację po instalacji\n" +
        "  /?, --help                ta pomoc\n\n" +
        "Instalacja odbywa się dla bieżącego użytkownika i nie wymaga uprawnień administratora.",
        "Lumen Player — installer\n\n" +
        "Usage:\n" +
        "  LumenPlayer-Setup.exe [options]\n\n" +
        "Options:\n" +
        "  /S, --silent              install without a window (for scripts)\n" +
        "  /DIR=PATH                 custom installation folder\n" +
        "  --no-desktop-shortcut     no desktop shortcut\n" +
        "  --no-start-menu-shortcut  no Start menu shortcut\n" +
        "  --no-associations         do not register file associations\n" +
        "  --launch                  launch the app after installation\n" +
        "  /?, --help                this help\n\n" +
        "Installation is per user and requires no administrator rights.");

    private static int RunSilent(Payload payload, InstallerOptions options)
    {
        try
        {
            var result = InstallEngine.Install(payload, options, progress: null);
            SetupLog.Write("Instalacja cicha zakończona: " + result.InstallDirectory);
            return 0;
        }
        catch (Exception ex)
        {
            SetupLog.Write("Błąd instalacji cichej: " + ex);
            return 1;
        }
    }
}
