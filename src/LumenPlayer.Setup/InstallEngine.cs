using System.Diagnostics;
using System.IO.Compression;
using System.Security;
using Microsoft.Win32;
using LumenPlayer.Integration;

namespace LumenPlayer.Setup;

internal static class SetupLog
{
    private static readonly object Sync = new();

    public static string LogPath => Path.Combine(Path.GetTempPath(), "LumenPlayer-Setup.log");

    public static void Write(string message)
    {
        try
        {
            lock (Sync)
            {
                File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // Logowanie nie może przerwać instalacji.
        }
    }
}

internal static class InstallEngine
{
    public static InstallResult Install(
        Payload payload,
        InstallerOptions options,
        IProgress<InstallProgress>? progress,
        CancellationToken cancellationToken = default)
    {
        var installDirectory = ValidateInstallDirectory(options.InstallDirectory);
        var executablePath = Path.Combine(installDirectory, ProductInfo.ExecutableName);

        SetupLog.Write($"Rozpoczęcie instalacji w: {installDirectory}");
        EnsureApplicationNotRunning();

        using var archive = payload.OpenArchive();
        var entries = archive.Entries.Where(entry => !string.IsNullOrEmpty(entry.Name)).ToList();
        if (!entries.Any(entry => string.Equals(entry.FullName.Replace('\\', '/'), ProductInfo.ExecutableName,
                StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException(SetupText.T(
                "Dane instalacyjne nie zawierają pliku LumenPlayer.exe.",
                "The installation data does not contain LumenPlayer.exe."));
        }

        var totalBytes = entries.Sum(entry => entry.Length);
        EnsureFreeSpace(installDirectory, totalBytes);

        var isExistingInstallation = IsExistingInstallation(installDirectory);
        var hasExistingContent = Directory.Exists(installDirectory) &&
                                 Directory.EnumerateFileSystemEntries(installDirectory).Any();
        if (hasExistingContent && !isExistingInstallation)
        {
            throw new InvalidOperationException(SetupText.T(
                "Wybrany folder nie jest pusty i nie zawiera rozpoznanej instalacji Lumen Player. " +
                "Dla bezpieczeństwa instalator nie usunie znajdujących się tam plików. " +
                "Wybierz pusty folder albo poprzednią instalację Lumen Player.",
                "The selected folder is not empty and does not contain a recognized Lumen Player " +
                "installation. For safety, the installer will not delete the files there. " +
                "Choose an empty folder or a previous Lumen Player installation."));
        }

        progress?.Report(new InstallProgress(0, SetupText.T(
            "Przygotowywanie folderu instalacji…",
            "Preparing the installation folder…")));
        PrepareDirectory(installDirectory, allowCleanup: isExistingInstallation);

        var extracted = 0L;
        var lastPercent = -1;
        foreach (var entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var destination = ResolveEntryPath(installDirectory, entry.FullName);
            var directory = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            entry.ExtractToFile(destination, overwrite: true);
            if (entry.LastWriteTime != default)
            {
                try
                {
                    File.SetLastWriteTime(destination, entry.LastWriteTime.LocalDateTime);
                }
                catch
                {
                    // Znacznik czasu jest opcjonalny.
                }
            }

            extracted += entry.Length;
            var percent = totalBytes <= 0 ? 60 : (int)Math.Clamp(extracted * 78 / totalBytes, 1, 78);
            if (percent != lastPercent)
            {
                lastPercent = percent;
                progress?.Report(new InstallProgress(percent, SetupText.T(
                    $"Kopiowanie plików… {percent}%",
                    $"Copying files… {percent}%")));
            }
        }

        if (!File.Exists(executablePath))
        {
            throw new InvalidOperationException(SetupText.T(
                "Po rozpakowaniu nie znaleziono LumenPlayer.exe.",
                "LumenPlayer.exe was not found after extraction."));
        }

        progress?.Report(new InstallProgress(84, SetupText.T("Tworzenie skrótów…", "Creating shortcuts…")));
        if (options.CreateStartMenuShortcut)
        {
            ShortcutService.Create(ShortcutService.StartMenuShortcutPath, executablePath);
        }
        else
        {
            ShortcutService.Delete(ShortcutService.StartMenuShortcutPath);
        }

        if (options.CreateDesktopShortcut)
        {
            ShortcutService.Create(ShortcutService.DesktopShortcutPath, executablePath);
        }
        else
        {
            ShortcutService.Delete(ShortcutService.DesktopShortcutPath);
        }

        progress?.Report(new InstallProgress(90, options.RegisterAssociations
            ? SetupText.T(
                "Rejestrowanie skojarzeń plików i miniatur…",
                "Registering file associations and thumbnails…")
            : SetupText.T(
                "Usuwanie starych skojarzeń plików…",
                "Removing old file associations…")));

        try
        {
            if (options.RegisterAssociations)
            {
                ShellRegistrar.RegisterFileAssociations(executablePath);
            }
            else
            {
                ShellRegistrar.UnregisterFileAssociations();
            }
        }
        catch (Exception ex)
        {
            SetupLog.Write("Nie udało się zarejestrować skojarzeń: " + ex);
            throw new InvalidOperationException(
                SetupText.T(
                    "Aplikacja została rozpakowana, ale nie udało się zarejestrować skojarzeń plików: ",
                    "The app was extracted, but file associations could not be registered: ") + ex.Message,
                ex);
        }

        progress?.Report(new InstallProgress(96, SetupText.T(
            "Rejestrowanie w panelu sterowania…",
            "Registering in Control Panel…")));
        ShellRegistrar.RegisterUninstallEntry(installDirectory, executablePath, totalBytes);
        ShellNotifications.NotifyAssociationsChanged();

        progress?.Report(new InstallProgress(100, SetupText.T(
            "Instalacja zakończona.",
            "Installation complete.")));
        SetupLog.Write("Instalacja zakończona pomyślnie.");

        if (options.LaunchAfterInstall)
        {
            try
            {
                Process.Start(new ProcessStartInfo(executablePath)
                {
                    UseShellExecute = true,
                    WorkingDirectory = installDirectory
                });
            }
            catch (Exception ex)
            {
                SetupLog.Write("Nie udało się uruchomić aplikacji: " + ex.Message);
            }
        }

        return new InstallResult(installDirectory, executablePath);
    }

    public static string ValidateInstallDirectory(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException(SetupText.T(
                "Nie wybrano folderu instalacji.",
                "No installation folder was selected."));
        }

        var full = Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')));
        var root = Path.GetPathRoot(full);
        if (string.IsNullOrEmpty(root) || string.Equals(
                full.TrimEnd(Path.DirectorySeparatorChar),
                root.TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(SetupText.T(
                "Nie można instalować bezpośrednio w katalogu głównym dysku.",
                "Cannot install directly in a drive root."));
        }

        full = full.TrimEnd(Path.DirectorySeparatorChar);

        var protectedDirectories = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        };

        foreach (var protectedDirectory in protectedDirectories.Where(value => !string.IsNullOrWhiteSpace(value)))
        {
            if (IsSameOrChildPath(full, protectedDirectory))
            {
                throw new ArgumentException(SetupText.T(
                    "Nie można instalować w folderach systemowych ani Program Files. " +
                    "Wybierz folder użytkownika, np. %LOCALAPPDATA%\\Programs\\Lumen Player.",
                    "Cannot install in system folders or Program Files. " +
                    "Choose a user folder, for example %LOCALAPPDATA%\\Programs\\Lumen Player."));
            }
        }

        if (full.Length > 240)
        {
            throw new ArgumentException(SetupText.T(
                "Ścieżka instalacji jest zbyt długa.",
                "The installation path is too long."));
        }

        return full;
    }

    public static bool IsExistingInstallation(string directory)
    {
        try
        {
            var fullDirectory = NormalizeDirectoryPath(directory);
            if (!File.Exists(Path.Combine(fullDirectory, ProductInfo.ExecutableName)))
            {
                return false;
            }

            // Sam plik o nazwie LumenPlayer.exe nie wystarcza do uznania folderu
            // za naszą instalację. Wymagamy zgodnego wpisu deinstalatora HKCU.
            var uninstallKeyPath = Path.Combine(
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall",
                ProductInfo.UninstallKeyName);
            using var uninstallKey = Registry.CurrentUser.OpenSubKey(uninstallKeyPath);
            var registeredDirectory = uninstallKey?.GetValue("InstallLocation") as string;
            if (string.IsNullOrWhiteSpace(registeredDirectory))
            {
                return false;
            }

            return string.Equals(
                NormalizeDirectoryPath(registeredDirectory),
                fullDirectory,
                StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or SecurityException)
        {
            SetupLog.Write("Nie można zweryfikować poprzedniej instalacji: " + ex.Message);
            return false;
        }
    }

    private static string NormalizeDirectoryPath(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'))));

    private static bool IsSameOrChildPath(string candidate, string parent)
    {
        var normalizedCandidate = NormalizeDirectoryPath(candidate);
        var normalizedParent = NormalizeDirectoryPath(parent);
        return string.Equals(normalizedCandidate, normalizedParent, StringComparison.OrdinalIgnoreCase) ||
               normalizedCandidate.StartsWith(
                   normalizedParent + Path.DirectorySeparatorChar,
                   StringComparison.OrdinalIgnoreCase);
    }

    public static void EnsureApplicationNotRunning()
    {
        var running = Process.GetProcesses()
            .Where(process =>
            {
                try
                {
                    return string.Equals(process.ProcessName, "LumenPlayer", StringComparison.OrdinalIgnoreCase);
                }
                catch
                {
                    return false;
                }
            })
            .Select(process =>
            {
                try
                {
                    return process.ProcessName;
                }
                finally
                {
                    process.Dispose();
                }
            })
            .ToList();

        if (running.Count > 0)
        {
            throw new InvalidOperationException(SetupText.T(
                "Lumen Player jest uruchomiony. Zamknij odtwarzacz i uruchom instalator ponownie.",
                "Lumen Player is running. Close the player and run the installer again."));
        }
    }

    private static void PrepareDirectory(string directory, bool allowCleanup)
    {
        Directory.CreateDirectory(directory);

        var items = Directory.EnumerateFileSystemEntries(directory).ToList();
        if (items.Count == 0)
        {
            return;
        }

        if (!allowCleanup || !IsExistingInstallation(directory))
        {
            throw new InvalidOperationException(SetupText.T(
                "Folder instalacji nie jest pusty i nie został rozpoznany jako istniejąca instalacja " +
                "Lumen Player. Jego zawartość nie zostanie usunięta.",
                "The installation folder is not empty and was not recognized as an existing Lumen " +
                "Player installation. Its contents will not be deleted."));
        }

        SetupLog.Write($"Czyszczenie poprzedniej instalacji Lumen Player ({items.Count} pozycji).");
        foreach (var item in items)
        {
            try
            {
                if (Directory.Exists(item))
                {
                    Directory.Delete(item, recursive: true);
                }
                else
                {
                    File.SetAttributes(item, FileAttributes.Normal);
                    File.Delete(item);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new InvalidOperationException(
                    SetupText.T(
                        $"Nie można usunąć pliku „{Path.GetFileName(item)}”. " +
                        "Zamknij programy korzystające z tego folderu i spróbuj ponownie.",
                        $"Cannot delete the file “{Path.GetFileName(item)}”. " +
                        "Close programs using this folder and try again."),
                    ex);
            }
        }
    }

    private static string ResolveEntryPath(string root, string entryName)
    {
        var relative = entryName.Replace('/', Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(relative))
        {
            throw new InvalidOperationException(SetupText.T(
                "Dane instalacyjne zawierają nieprawidłową ścieżkę.",
                "The installation data contains an invalid path."));
        }

        var destination = Path.GetFullPath(Path.Combine(root, relative));
        var prefix = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!destination.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(SetupText.T(
                "Dane instalacyjne próbują zapisać plik poza folderem instalacji.",
                "The installation data tries to write a file outside the installation folder."));
        }

        return destination;
    }

    private static void EnsureFreeSpace(string directory, long requiredBytes)
    {
        try
        {
            var root = Path.GetPathRoot(directory);
            if (string.IsNullOrEmpty(root))
            {
                return;
            }

            var drive = new DriveInfo(root);
            if (drive.IsReady && drive.AvailableFreeSpace < requiredBytes + 200L * 1024 * 1024)
            {
                throw new InvalidOperationException(SetupText.T(
                    $"Za mało miejsca na dysku {drive.Name}. " +
                    $"Wymagane: {FormatSize(requiredBytes + 200L * 1024 * 1024)}, " +
                    $"dostępne: {FormatSize(drive.AvailableFreeSpace)}.",
                    $"Not enough space on drive {drive.Name}. " +
                    $"Required: {FormatSize(requiredBytes + 200L * 1024 * 1024)}, " +
                    $"available: {FormatSize(drive.AvailableFreeSpace)}."));
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or SecurityException)
        {
            SetupLog.Write("Nie można sprawdzić wolnego miejsca: " + ex.Message);
        }
    }

    private static string FormatSize(long bytes) =>
        bytes >= 1024L * 1024 * 1024
            ? $"{bytes / (1024.0 * 1024 * 1024):0.#} GB"
            : $"{bytes / (1024.0 * 1024):0} MB";
}
