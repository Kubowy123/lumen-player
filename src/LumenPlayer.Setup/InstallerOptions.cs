namespace LumenPlayer.Setup;

internal sealed class InstallerOptions
{
    public string InstallDirectory { get; private set; } = DefaultInstallDirectory;
    public bool CreateDesktopShortcut { get; private set; } = true;
    public bool CreateStartMenuShortcut { get; private set; } = true;
    public bool RegisterAssociations { get; private set; } = true;
    public bool LaunchAfterInstall { get; private set; }
    public bool Silent { get; private set; }
    public bool ShowHelp { get; private set; }
    public string? Error { get; private set; }

    public static string DefaultInstallDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs",
        "Lumen Player");

    public static InstallerOptions Parse(IReadOnlyList<string> args)
    {
        var options = new InstallerOptions();
        for (var i = 0; i < args.Count; i++)
        {
            var argument = args[i];
            switch (argument.ToLowerInvariant())
            {
                case "/s":
                case "--silent":
                    options.Silent = true;
                    break;
                case "/?":
                case "--help":
                case "/help":
                    options.ShowHelp = true;
                    break;
                case "--no-desktop-shortcut":
                    options.CreateDesktopShortcut = false;
                    break;
                case "--no-start-menu-shortcut":
                    options.CreateStartMenuShortcut = false;
                    break;
                case "--no-associations":
                    options.RegisterAssociations = false;
                    break;
                case "--launch":
                    options.LaunchAfterInstall = true;
                    break;
                case "/dir":
                case "/d":
                case "--dir":
                case "--directory":
                    if (i + 1 >= args.Count)
                    {
                        options.Error = SetupText.T(
                            "Brak ścieżki po parametrze ",
                            "Missing path after parameter ") + argument + ".";
                        return options;
                    }

                    options.InstallDirectory = args[++i];
                    break;
                default:
                    if (argument.StartsWith("/D=", StringComparison.OrdinalIgnoreCase))
                    {
                        options.InstallDirectory = argument[3..];
                    }
                    else if (argument.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase))
                    {
                        options.InstallDirectory = argument[6..];
                    }
                    else if (!argument.StartsWith('/') && !argument.StartsWith('-'))
                    {
                        options.Error = SetupText.T("Nieznany parametr: ", "Unknown parameter: ") + argument;
                        return options;
                    }

                    break;
            }
        }

        return options;
    }

    public void SetInstallDirectory(string path) => InstallDirectory = path;

    public void SetShortcuts(bool desktop, bool startMenu)
    {
        CreateDesktopShortcut = desktop;
        CreateStartMenuShortcut = startMenu;
    }

    public void SetAssociations(bool register) => RegisterAssociations = register;

    public void SetLaunchAfterInstall(bool launch) => LaunchAfterInstall = launch;
}

internal sealed record InstallProgress(int Percent, string Status);

internal sealed record InstallResult(string InstallDirectory, string ExecutablePath);
