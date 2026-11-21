using Microsoft.Win32;

namespace LumenPlayer.Integration;

/// <summary>
/// Rejestruje Lumen Player w rejestrze użytkownika (HKCU): ProgID plików, wpisy
/// „Otwórz za pomocą”, wpis w Ustawieniach → Aplikacje domyślne oraz program odinstalowania.
/// Wszystko odbywa się bez uprawnień administratora.
/// </summary>
public static class ShellRegistrar
{
    private const string ClassesRoot = @"Software\Classes";
    private const string UninstallRoot = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string AppPathsRoot = @"Software\Microsoft\Windows\CurrentVersion\App Paths";
    private const string RegisteredApplicationsRoot = @"Software\RegisteredApplications";
    private const string FileExtsRoot = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts";

    // Wbudowany w Windows program obsługi miniatur („Property Thumbnail Handler”,
    // shell32.dll). Korzysta z kodeków Media Foundation, więc dla .mp4/.mkv itp.
    // Eksplorator pokazuje klatkę filmu zamiast ikony aplikacji.
    public const string ThumbnailProviderKey = "{e357fccd-a995-4576-b01f-234630154e96}";
    public const string ExtractImageKey = "{BB2E617C-0920-11D1-9A0B-00C04FC2D6C1}";
    public const string PropertyThumbnailHandlerClsid = "{9DBD2C50-62AD-11D0-B806-00C04FD706EC}";

    public static bool IsRegistered
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                Path.Combine(ClassesRoot, MediaTypeCatalog.All[0].ProgId));
            return key is not null;
        }
    }

    /// <summary>Rejestruje ProgID, skojarzenia „Otwórz za pomocą” i możliwość wyboru w Ustawieniach.</summary>
    public static void RegisterFileAssociations(string executablePath)
    {
        if (!File.Exists(executablePath))
        {
            throw new FileNotFoundException("Nie znaleziono pliku LumenPlayer.exe.", executablePath);
        }

        var quotedExe = $"\"{executablePath}\"";
        using var state = CreateKey(ProductInfo.RegistrationStateKeyPath);

        using (var classes = CreateKey(ClassesRoot))
        {
            foreach (var type in MediaTypeCatalog.All)
            {
                RegisterProgramId(classes, type, quotedExe, executablePath);
                RegisterOpenWith(classes, type, state);
                EnsureThumbnailSupport(classes, type, state);
            }

            RegisterApplication(classes, quotedExe, executablePath);
        }

        using (var appPaths = CreateKey(AppPathsRoot))
        {
            appPaths.SetValue(ProductInfo.ExecutableName, executablePath, RegistryValueKind.String);
        }

        RegisterCapabilities(executablePath);
        ShellNotifications.NotifyAssociationsChanged();
    }

    /// <summary>Usuwa wyłącznie wpisy utworzone przez Lumen Player.</summary>
    public static void UnregisterFileAssociations()
    {
        var state = Registry.CurrentUser.OpenSubKey(ProductInfo.RegistrationStateKeyPath);
        try
        {
            using var classes = Registry.CurrentUser.OpenSubKey(ClassesRoot, writable: true);
            if (classes is not null)
            {
                foreach (var type in MediaTypeCatalog.All)
                {
                    RemoveOpenWith(classes, type);
                    RemoveThumbnailSupport(classes, type, state);
                    SafeDeleteSubKeyTree(classes, type.ProgId);
                }

                SafeDeleteSubKeyTree(classes, Path.Combine("Applications", ProductInfo.ExecutableName));
            }
        }
        finally
        {
            state?.Dispose();
        }

        using (var appPaths = Registry.CurrentUser.OpenSubKey(AppPathsRoot, writable: true))
        {
            appPaths?.DeleteValue(ProductInfo.ExecutableName, throwOnMissingValue: false);
        }

        using (var registered = Registry.CurrentUser.OpenSubKey(RegisteredApplicationsRoot, writable: true))
        {
            registered?.DeleteValue(ProductInfo.RegisteredApplicationName, throwOnMissingValue: false);
        }

        SafeDeleteSubKeyTree(Registry.CurrentUser, ProductInfo.CapabilitiesKeyPath);
        SafeDeleteSubKeyTree(Registry.CurrentUser, ProductInfo.RegistrationStateKeyPath);

        // Usuwamy klucz Software\LumenPlayer tylko wtedy, gdy nie ma już innych danych.
        try
        {
            using var productKey = Registry.CurrentUser.OpenSubKey(@"Software\LumenPlayer");
            if (productKey is not null)
            {
                productKey.Close();
                Registry.CurrentUser.DeleteSubKey(@"Software\LumenPlayer", throwOnMissingSubKey: false);
            }
        }
        catch
        {
            // Klucz może być używany przez inną instancję — nie blokujemy odinstalowania.
        }

        ShellNotifications.NotifyAssociationsChanged();
    }

    public static void RegisterUninstallEntry(
        string installDirectory,
        string executablePath,
        long estimatedSizeBytes)
    {
        using var key = CreateKey(Path.Combine(UninstallRoot, ProductInfo.UninstallKeyName));
        key.SetValue("DisplayName", ProductInfo.Name, RegistryValueKind.String);
        key.SetValue("DisplayVersion", ProductInfo.Version, RegistryValueKind.String);
        key.SetValue("Publisher", ProductInfo.Publisher, RegistryValueKind.String);
        key.SetValue("DisplayIcon", $"\"{executablePath}\",0", RegistryValueKind.String);
        key.SetValue("InstallLocation", installDirectory, RegistryValueKind.String);
        key.SetValue("UninstallString", $"\"{executablePath}\" --uninstall", RegistryValueKind.String);
        key.SetValue("QuietUninstallString", $"\"{executablePath}\" --uninstall --silent", RegistryValueKind.String);
        key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"), RegistryValueKind.String);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        key.SetValue("EstimatedSize", (int)Math.Clamp(estimatedSizeBytes / 1024, 1, int.MaxValue), RegistryValueKind.DWord);
    }

    public static void RemoveUninstallEntry()
    {
        SafeDeleteSubKeyTree(Registry.CurrentUser, Path.Combine(UninstallRoot, ProductInfo.UninstallKeyName));
    }

    private static void RegisterProgramId(RegistryKey classes, MediaType type, string quotedExe, string executablePath)
    {
        using var progId = classes.CreateSubKey(type.ProgId, writable: true)
                           ?? throw new InvalidOperationException($"Nie można utworzyć ProgID {type.ProgId}.");

        progId.SetValue(null, type.FriendlyName, RegistryValueKind.String);
        progId.SetValue("FriendlyTypeName", type.FriendlyName, RegistryValueKind.String);
        progId.SetValue("AppUserModelID", "LumenPlayer.App", RegistryValueKind.String);

        using (var icon = progId.CreateSubKey("DefaultIcon", writable: true))
        {
            icon?.SetValue(null, $"\"{executablePath}\",0", RegistryValueKind.String);
        }

        using (var open = progId.CreateSubKey(@"shell\open", writable: true))
        {
            open?.SetValue(null, "Odtwórz w Lumen Player", RegistryValueKind.String);
            open?.SetValue("FriendlyAppName", ProductInfo.Name, RegistryValueKind.String);

            using var command = open?.CreateSubKey("command", writable: true);
            command?.SetValue(null, $"{quotedExe} \"%1\"", RegistryValueKind.String);
        }

        using (var play = progId.CreateSubKey(@"shell\play", writable: true))
        {
            play?.SetValue(null, "Odtwórz w Lumen Player", RegistryValueKind.String);

            using var command = play?.CreateSubKey("command", writable: true);
            command?.SetValue(null, $"{quotedExe} \"%1\"", RegistryValueKind.String);
        }
    }

    private static void RegisterApplication(RegistryKey classes, string quotedExe, string executablePath)
    {
        using var application = classes.CreateSubKey(
            Path.Combine("Applications", ProductInfo.ExecutableName), writable: true);
        if (application is null) return;

        application.SetValue("FriendlyAppName", ProductInfo.Name, RegistryValueKind.String);
        application.SetValue("ApplicationCompany", ProductInfo.Publisher, RegistryValueKind.String);
        application.SetValue("DefaultIcon", $"\"{executablePath}\",0", RegistryValueKind.String);

        using (var supported = application.CreateSubKey("SupportedTypes", writable: true))
        {
            foreach (var type in MediaTypeCatalog.All)
            {
                supported?.SetValue(type.Extension, string.Empty, RegistryValueKind.String);
            }
        }

        using var command = application.CreateSubKey(@"shell\open\command", writable: true);
        command?.SetValue(null, $"{quotedExe} \"%1\"", RegistryValueKind.String);
    }

    private static void RegisterOpenWith(RegistryKey classes, MediaType type, RegistryKey state)
    {
        using var extension = classes.CreateSubKey(type.Extension, writable: true);
        if (extension is null) return;

        using (var openWith = extension.CreateSubKey("OpenWithProgids", writable: true))
        {
            openWith?.SetValue(type.ProgId, string.Empty, RegistryValueKind.String);
        }

        // PerceivedType decyduje m.in. o tym, czy Explorer w ogóle próbuje tworzyć miniaturę.
        if (!HasPerceivedType(type.Extension))
        {
            extension.SetValue("PerceivedType", MediaTypeCatalog.PerceivedType(type), RegistryValueKind.String);
            state.SetValue("PerceivedType:" + type.Extension, 1, RegistryValueKind.DWord);
        }

        // Lista „Otwórz za pomocą” w Windows korzysta też z FileExts.
        using var fileExt = Registry.CurrentUser.CreateSubKey(
            Path.Combine(FileExtsRoot, type.Extension, "OpenWithProgids"), writable: true);
        fileExt?.SetValue(type.ProgId, string.Empty, RegistryValueKind.String);
    }

    private static void EnsureThumbnailSupport(RegistryKey classes, MediaType type, RegistryKey state)
    {
        if (type.Kind != MediaKind.Video)
        {
            return;
        }

        if (HasThumbnailHandler(type.Extension))
        {
            return;
        }

        using var extension = classes.CreateSubKey(type.Extension, writable: true);
        if (extension is null) return;

        using (var thumbnail = extension.CreateSubKey(
                   Path.Combine("ShellEx", ThumbnailProviderKey), writable: true))
        {
            thumbnail?.SetValue(null, PropertyThumbnailHandlerClsid, RegistryValueKind.String);
        }

        using (var extract = extension.CreateSubKey(
                   Path.Combine("ShellEx", ExtractImageKey), writable: true))
        {
            extract?.SetValue(null, PropertyThumbnailHandlerClsid, RegistryValueKind.String);
        }

        state.SetValue("Thumbnail:" + type.Extension, 1, RegistryValueKind.DWord);
    }

    private static void RemoveOpenWith(RegistryKey classes, MediaType type)
    {
        using (var openWith = classes.OpenSubKey(
                   Path.Combine(type.Extension, "OpenWithProgids"), writable: true))
        {
            openWith?.DeleteValue(type.ProgId, throwOnMissingValue: false);
        }

        using (var fileExt = Registry.CurrentUser.OpenSubKey(
                   Path.Combine(FileExtsRoot, type.Extension, "OpenWithProgids"), writable: true))
        {
            fileExt?.DeleteValue(type.ProgId, throwOnMissingValue: false);
        }
    }

    private static void RemoveThumbnailSupport(RegistryKey classes, MediaType type, RegistryKey? state)
    {
        if (type.Kind != MediaKind.Video)
        {
            return;
        }

        using var extension = classes.OpenSubKey(type.Extension, writable: true);
        if (extension is null) return;

        if (state?.GetValue("Thumbnail:" + type.Extension) is not null)
        {
            foreach (var handlerKey in new[] { ThumbnailProviderKey, ExtractImageKey })
            {
                using var handler = extension.OpenSubKey(Path.Combine("ShellEx", handlerKey), writable: true);
                if (handler?.GetValue(null) as string == PropertyThumbnailHandlerClsid)
                {
                    extension.DeleteSubKeyTree(Path.Combine("ShellEx", handlerKey), throwOnMissingSubKey: false);
                }
            }

            try
            {
                using var shellEx = extension.OpenSubKey("ShellEx");
                if (shellEx is not null && shellEx.SubKeyCount == 0 && shellEx.ValueCount == 0)
                {
                    extension.DeleteSubKey("ShellEx", throwOnMissingSubKey: false);
                }
            }
            catch
            {
                // Pomijamy — pusty klucz nie przeszkadza.
            }
        }

        if (state?.GetValue("PerceivedType:" + type.Extension) is not null)
        {
            extension.DeleteValue("PerceivedType", throwOnMissingValue: false);
        }
    }

    private static void RegisterCapabilities(string executablePath)
    {
        using (var capabilities = CreateKey(ProductInfo.CapabilitiesKeyPath))
        {
            capabilities.SetValue("ApplicationName", ProductInfo.Name, RegistryValueKind.String);
            capabilities.SetValue(
                "ApplicationDescription",
                "Zaawansowany odtwarzacz multimedialny (mpv + WPF) z transkrypcją mowy.",
                RegistryValueKind.String);
            capabilities.SetValue("ApplicationIcon", $"\"{executablePath}\",0", RegistryValueKind.String);

            using var associations = capabilities.CreateSubKey("FileAssociations", writable: true);
            foreach (var type in MediaTypeCatalog.All)
            {
                associations?.SetValue(type.Extension, type.ProgId, RegistryValueKind.String);
            }
        }

        using var registered = CreateKey(RegisteredApplicationsRoot);
        registered.SetValue(
            ProductInfo.RegisteredApplicationName,
            ProductInfo.CapabilitiesKeyPath,
            RegistryValueKind.String);
    }

    private static bool HasPerceivedType(string extension)
    {
        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Default);
            using var key = baseKey.OpenSubKey(Path.Combine(ClassesRoot, extension));
            if (key?.GetValue("PerceivedType") is string value && !string.IsNullOrWhiteSpace(value))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasThumbnailHandler(string extension)
    {
        // Wywoływane tylko dla plików wideo — systemowy program obsługi miniatur
        // jest rejestrowany dla typu postrzeganego „video”.
        var candidates = new[]
        {
            Path.Combine(ClassesRoot, extension, "ShellEx", ThumbnailProviderKey),
            Path.Combine(ClassesRoot, "SystemFileAssociations", extension, "ShellEx", ThumbnailProviderKey),
            Path.Combine(ClassesRoot, "SystemFileAssociations", "video", "ShellEx", ThumbnailProviderKey)
        };

        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Default);
            foreach (var candidate in candidates)
            {
                using var key = baseKey.OpenSubKey(candidate);
                if (key?.GetValue(null) is string value && !string.IsNullOrWhiteSpace(value))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static RegistryKey CreateKey(string path) =>
        Registry.CurrentUser.CreateSubKey(path, writable: true)
        ?? throw new InvalidOperationException($"Nie można utworzyć klucza rejestru: HKCU\\{path}");

    private static void SafeDeleteSubKeyTree(RegistryKey root, string path)
    {
        try
        {
            root.DeleteSubKeyTree(path, throwOnMissingSubKey: false);
        }
        catch
        {
            // Klucz może być zablokowany — odinstalowanie ma kontynuować.
        }
    }
}
