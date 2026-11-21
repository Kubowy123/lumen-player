using System.Diagnostics;
using System.Windows;
using LumenPlayer.Integration;

namespace LumenPlayer.App.Infrastructure;

/// <summary>
/// Odinstalowanie uruchamiane przez panel sterowania:
/// <c>LumenPlayer.exe --uninstall</c>. Usuwa skróty, wpisy rejestru i pliki programu,
/// pozostawiając ustawienia, historię oraz modele w <c>%APPDATA%\LumenPlayer</c>.
/// </summary>
public static class Uninstaller
{
    public static bool IsRequested(IReadOnlyList<string> args) =>
        args.Any(argument => string.Equals(argument, "--uninstall", StringComparison.OrdinalIgnoreCase));

    public static int Run(IReadOnlyList<string> args)
    {
        var silent = args.Any(argument => string.Equals(argument, "--silent", StringComparison.OrdinalIgnoreCase));

        if (!silent)
        {
            var answer = MessageBox.Show(
                "Odinstalować Lumen Player?\n\n" +
                "Usunięte zostaną pliki programu, skróty i skojarzenia plików.\n" +
                "Ustawienia, historia i modele w %APPDATA%\\LumenPlayer zostaną zachowane.",
                AppInfo.Name,
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);

            if (answer != MessageBoxResult.Yes)
            {
                return 0;
            }
        }

        try
        {
            ShortcutService.DeleteAll();
            ShellRegistrar.UnregisterFileAssociations();
            ShellRegistrar.RemoveUninstallEntry();
            ShellNotifications.NotifyAssociationsChanged();

            ScheduleApplicationDirectoryRemoval(AppContext.BaseDirectory);

            if (!silent)
            {
                MessageBox.Show(
                    "Lumen Player został odinstalowany.\n\n" +
                    "Pozostałe pliki programu zostaną usunięte automatycznie.\n" +
                    "Twoje ustawienia i modele pozostały w %APPDATA%\\LumenPlayer.",
                    AppInfo.Name,
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }

            return 0;
        }
        catch (Exception ex)
        {
            if (!silent)
            {
                MessageBox.Show(
                    "Nie udało się całkowicie odinstalować Lumen Player:\n" + ex.Message,
                    AppInfo.Name,
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }

            return 1;
        }
    }

    /// <summary>
    /// Proces nie może usunąć własnego pliku .exe, dlatego uruchamiamy krótki skrypt
    /// w folderze tymczasowym, który czeka na zakończenie aplikacji i usuwa jej katalog.
    /// </summary>
    private static void ScheduleApplicationDirectoryRemoval(string directory)
    {
        var target = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar);
        if (string.IsNullOrWhiteSpace(target) ||
            string.Equals(target, Path.GetPathRoot(target)?.TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var scriptPath = Path.Combine(Path.GetTempPath(), $"lumen-uninstall-{Guid.NewGuid():N}.cmd");
        var script =
            "@echo off\r\n" +
            "cd /d \"%TEMP%\"\r\n" +
            "timeout /t 3 /nobreak >nul\r\n" +
            "for /l %%i in (1,1,15) do (\r\n" +
            $"  rmdir /s /q \"{target}\" 2>nul\r\n" +
            $"  if not exist \"{target}\" goto done\r\n" +
            "  timeout /t 1 /nobreak >nul\r\n" +
            ")\r\n" +
            ":done\r\n" +
            "del \"%~f0\"\r\n";

        try
        {
            File.WriteAllText(scriptPath, script);
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c \"\"{scriptPath}\"\"",
                WorkingDirectory = Path.GetTempPath(),
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });
        }
        catch
        {
            // Jeżeli nie uda się zaplanować usunięcia, użytkownik może usunąć folder ręcznie.
        }
    }
}
