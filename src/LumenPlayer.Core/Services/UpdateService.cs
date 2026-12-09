using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LumenPlayer.Core.Localization;

namespace LumenPlayer.Core.Services;

/// <summary>Wersja aplikacji w formacie ROK.UPDATE.FIX.</summary>
public readonly record struct AppVersion(int Year, int Update, int Fix) : IComparable<AppVersion>
{
    private static readonly Regex VersionPattern = new(
        @"(?<!\d)(\d{1,4})\.(\d{1,4})\.(\d{1,4})(?!\d)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool TryParse(string? text, out AppVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var match = VersionPattern.Match(text);
        if (!match.Success)
        {
            return false;
        }

        if (!TryPart(match.Groups[1].Value, out var year) ||
            !TryPart(match.Groups[2].Value, out var update) ||
            !TryPart(match.Groups[3].Value, out var fix))
        {
            return false;
        }

        version = new AppVersion(year, update, fix);
        return true;
    }

    public static AppVersion Parse(string text) =>
        TryParse(text, out var version)
            ? version
            : throw new FormatException(LocalizationService.Instance.F("Nieprawidłowa wersja: {0}", text));

    public int CompareTo(AppVersion other)
    {
        var result = Year.CompareTo(other.Year);
        if (result != 0) return result;
        result = Update.CompareTo(other.Update);
        return result != 0 ? result : Fix.CompareTo(other.Fix);
    }

    public static bool operator >(AppVersion left, AppVersion right) => left.CompareTo(right) > 0;
    public static bool operator <(AppVersion left, AppVersion right) => left.CompareTo(right) < 0;
    public static bool operator >=(AppVersion left, AppVersion right) => left.CompareTo(right) >= 0;
    public static bool operator <=(AppVersion left, AppVersion right) => left.CompareTo(right) <= 0;

    public override string ToString() => $"{Year}.{Update}.{Fix}";

    private static bool TryPart(string value, out int part) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out part);
}

public sealed record UpdateAsset(string Name, Uri DownloadUrl, long Size);

public sealed record UpdateRelease(
    AppVersion Version,
    string TagName,
    string DisplayName,
    string? Notes,
    Uri? ReleasePage,
    UpdateAsset Installer,
    UpdateAsset? Checksums);

/// <summary>Odczyt odpowiedzi GitHub Releases API (bez zależności od WPF).</summary>
public static class GitHubReleaseParser
{
    private const string InstallerPrefix = "LumenPlayer-";
    private const string InstallerSuffix = "-Setup.exe";

    public static UpdateRelease? ParseLatest(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (IsTrue(root, "draft") || IsTrue(root, "prerelease"))
        {
            return null;
        }

        var assets = ReadAssets(root);
        var installers = assets
            .Where(asset => asset.Name.StartsWith(InstallerPrefix, StringComparison.OrdinalIgnoreCase) &&
                            asset.Name.EndsWith(InstallerSuffix, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var installer = installers
            .Select(asset => (Asset: asset, Version: AppVersion.TryParse(asset.Name, out var version) ? version : (AppVersion?)null))
            .Where(candidate => candidate.Version is not null)
            .OrderByDescending(candidate => candidate.Version!.Value)
            .Select(candidate => candidate.Asset)
            .FirstOrDefault()
            ?? installers.FirstOrDefault();

        if (installer is null)
        {
            return null;
        }

        var tagName = GetString(root, "tag_name") ?? string.Empty;
        var displayName = GetString(root, "name") ?? tagName;
        var versionSource = AppVersion.TryParse(tagName, out var tagVersion)
            ? tagVersion
            : AppVersion.TryParse(displayName, out var nameVersion)
                ? nameVersion
                : AppVersion.TryParse(installer.Name, out var assetVersion)
                    ? assetVersion
                    : (AppVersion?)null;

        if (versionSource is null)
        {
            return null;
        }

        var checksums = assets.FirstOrDefault(asset =>
            string.Equals(asset.Name, "SHA256.txt", StringComparison.OrdinalIgnoreCase));

        return new UpdateRelease(
            versionSource.Value,
            tagName,
            displayName,
            GetString(root, "body"),
            ReadUri(root, "html_url"),
            installer,
            checksums);
    }

    private static List<UpdateAsset> ReadAssets(JsonElement root)
    {
        var assets = new List<UpdateAsset>();
        if (!root.TryGetProperty("assets", out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return assets;
        }

        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var name = GetString(item, "name");
            var url = ReadUri(item, "browser_download_url");
            if (string.IsNullOrWhiteSpace(name) || url is null)
            {
                continue;
            }

            var size = item.TryGetProperty("size", out var sizeElement) &&
                       sizeElement.ValueKind == JsonValueKind.Number &&
                       sizeElement.TryGetInt64(out var parsedSize)
                ? parsedSize
                : 0;

            assets.Add(new UpdateAsset(name, url, size));
        }

        return assets;
    }

    private static bool IsTrue(JsonElement root, string property) =>
        root.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.True;

    private static string? GetString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static Uri? ReadUri(JsonElement element, string property)
    {
        var text = GetString(element, property);
        return Uri.TryCreate(text, UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri
            : null;
    }
}

/// <summary>Odczytywanie sumy SHA-256 z pliku w formacie <c>hash  nazwa-pliku</c>.</summary>
public static class Sha256Text
{
    public static string? FindHash(string text, string fileName)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(fileName))
        {
            return null;
        }

        string? loneHash = null;
        var hashLines = 0;
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length < 64)
            {
                continue;
            }

            var candidate = line[..64];
            if (!IsHex(candidate))
            {
                continue;
            }

            hashLines++;
            var hash = candidate.ToUpperInvariant();
            var rest = line[64..].Trim();
            if (rest.StartsWith('*'))
            {
                rest = rest[1..].Trim();
            }

            if (rest.Length == 0)
            {
                loneHash ??= hash;
                continue;
            }

            if (string.Equals(Path.GetFileName(rest), fileName, StringComparison.OrdinalIgnoreCase))
            {
                return hash;
            }
        }

        return hashLines == 1 ? loneHash : null;
    }

    private static bool IsHex(string value)
    {
        foreach (var character in value)
        {
            if (!Uri.IsHexDigit(character))
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>
/// Sprawdzanie, pobieranie i uruchamianie aktualizacji z publicznych wydań GitHub.
/// Pobrany instalator jest zawsze weryfikowany sumą SHA-256 z wydania.
/// </summary>
public sealed class UpdateService : IDisposable
{
    public const string RepositorySlug = "Kubowy123/lumen-player";
    public static readonly Uri DefaultReleaseApi =
        new($"https://api.github.com/repos/{RepositorySlug}/releases/latest", UriKind.Absolute);

    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(25);
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(20);

    private readonly HttpClient _http;
    private readonly bool _ownsHttpClient;
    private readonly IAppLogger? _logger;

    public UpdateService(
        AppVersion currentVersion,
        IAppLogger? logger = null,
        HttpClient? httpClient = null,
        Uri? releaseApi = null)
    {
        CurrentVersion = currentVersion;
        _logger = logger;
        _http = httpClient ?? new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        _ownsHttpClient = httpClient is null;
        ReleaseApi = releaseApi ?? DefaultReleaseApi;

        if (_http.DefaultRequestHeaders.UserAgent.Count == 0)
        {
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("LumenPlayer-Updater/1.0");
        }
    }

    public AppVersion CurrentVersion { get; }
    public Uri ReleaseApi { get; }

    /// <summary>Zwraca nowsze wydanie albo <c>null</c>, gdy zainstalowana wersja jest aktualna.</summary>
    public async Task<UpdateRelease?> CheckForUpdateAsync(CancellationToken cancellationToken = default)
    {
        using var timeout = CreateTimeout(CheckTimeout, cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Get, ReleaseApi);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");

        using var response = await _http
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
            .ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
        var release = GitHubReleaseParser.ParseLatest(json);
        if (release is null || release.Version.CompareTo(CurrentVersion) <= 0)
        {
            return null;
        }

        _logger?.Info($"Dostępna aktualizacja {release.Version} (bieżąca {CurrentVersion}).");
        return release;
    }

    /// <summary>
    /// Pobiera instalator do folderu tymczasowego i weryfikuje jego sumę SHA-256.
    /// Zwraca ścieżkę gotowego pliku.
    /// </summary>
    public async Task<string> DownloadInstallerAsync(
        UpdateRelease release,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(release);

        var fileName = Path.GetFileName(release.Installer.Name);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new InvalidDataException(LocalizationService.Instance.T("Wydanie nie zawiera prawidłowej nazwy instalatora."));
        }

        var directory = Path.Combine(Path.GetTempPath(), "LumenPlayer", "Updates");
        Directory.CreateDirectory(directory);
        var targetPath = Path.Combine(directory, fileName);
        var temporaryPath = targetPath + ".part";

        try
        {
            using var timeout = CreateTimeout(DownloadTimeout, cancellationToken);
            using var response = await _http
                .GetAsync(release.Installer.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? release.Installer.Size;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var source = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false))
            await using (var destination = new FileStream(
                             temporaryPath,
                             FileMode.Create,
                             FileAccess.Write,
                             FileShare.None,
                             81920,
                             useAsync: true))
            {
                var buffer = new byte[81920];
                long received = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, timeout.Token).ConfigureAwait(false)) > 0)
                {
                    await destination.WriteAsync(buffer.AsMemory(0, read), timeout.Token).ConfigureAwait(false);
                    hash.AppendData(buffer, 0, read);
                    received += read;
                    if (totalBytes > 0)
                    {
                        progress?.Report(Math.Clamp((double)received / totalBytes, 0, 1));
                    }
                }
            }

            progress?.Report(1);
            var actualHash = Convert.ToHexString(hash.GetHashAndReset());
            var expectedHash = await TryGetExpectedHashAsync(release, fileName, cancellationToken).ConfigureAwait(false);
            if (expectedHash is null)
            {
                throw new InvalidDataException(
                    LocalizationService.Instance.T("Nie można zweryfikować aktualizacji: wydanie nie zawiera sumy SHA-256 dla instalatora."));
            }

            if (!CryptographicOperations.FixedTimeEquals(
                    Convert.FromHexString(expectedHash),
                    Convert.FromHexString(actualHash)))
            {
                throw new InvalidDataException(
                    LocalizationService.Instance.T("Pobrany instalator ma nieprawidłową sumę SHA-256. Aktualizacja została przerwana."));
            }

            File.Move(temporaryPath, targetPath, overwrite: true);
            _logger?.Info($"Pobrano i zweryfikowano aktualizację: {targetPath}");
            return targetPath;
        }
        catch
        {
            TryDelete(temporaryPath);
            throw;
        }
    }

    /// <summary>
    /// Uruchamia instalator po zakończeniu bieżącego procesu. Instalator działa cicho,
    /// zachowuje folder instalacji i ponownie uruchamia aplikację.
    /// </summary>
    public void LaunchInstaller(string installerPath, string installDirectory)
    {
        if (!File.Exists(installerPath))
        {
            throw new FileNotFoundException(LocalizationService.Instance.T("Nie znaleziono pobranego instalatora."), installerPath);
        }

        var directory = Path.GetFullPath(installDirectory).TrimEnd(Path.DirectorySeparatorChar);
        var scriptPath = Path.Combine(
            Path.GetTempPath(),
            $"lumen-update-{Guid.NewGuid():N}.cmd");

        var script = string.Join("\r\n",
            "@echo off",
            "set \"installer=%LUMEN_UPDATE_INSTALLER%\"",
            "set \"installDir=%LUMEN_UPDATE_DIR%\"",
            "set tries=0",
            ":wait",
            "tasklist /FI \"IMAGENAME eq LumenPlayer.exe\" 2>nul | find /I \"LumenPlayer.exe\" >nul",
            "if errorlevel 1 goto install",
            "set /a tries+=1",
            "if %tries% GEQ 30 goto install",
            "ping 127.0.0.1 -n 2 >nul",
            "goto wait",
            ":install",
            "start \"\" /wait \"%installer%\" /S /DIR=\"%installDir%\" --launch",
            "del \"%~f0\"",
            "");

        // Ścieżki przekazujemy przez zmienne środowiskowe (Unicode), aby batch
        // zapisany w ASCII nie uszkodził polskich znaków w nazwach folderów.
        File.WriteAllText(scriptPath, script, Encoding.ASCII);
        _logger?.Info($"Uruchamianie instalatora aktualizacji: {installerPath}");

        var startInfo = new ProcessStartInfo("cmd.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = directory,
            ArgumentList = { "/c", scriptPath }
        };
        startInfo.Environment["LUMEN_UPDATE_INSTALLER"] = installerPath;
        startInfo.Environment["LUMEN_UPDATE_DIR"] = directory;
        Process.Start(startInfo);
    }

    private async Task<string?> TryGetExpectedHashAsync(
        UpdateRelease release,
        string fileName,
        CancellationToken cancellationToken)
    {
        if (release.Checksums is null)
        {
            return null;
        }

        using var timeout = CreateTimeout(CheckTimeout, cancellationToken);
        try
        {
            var text = await _http
                .GetStringAsync(release.Checksums.DownloadUrl, timeout.Token)
                .ConfigureAwait(false);
            return Sha256Text.FindHash(text, fileName);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            _logger?.Warn($"Nie udało się pobrać sumy SHA-256: {ex.Message}");
            throw new InvalidDataException(
                LocalizationService.Instance.T("Nie można pobrać sumy SHA-256 aktualizacji. Spróbuj ponownie później."), ex);
        }
    }

    private static CancellationTokenSource CreateTimeout(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        source.CancelAfter(timeout);
        return source;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Plik tymczasowy nie może przesłonić właściwego błędu.
        }
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _http.Dispose();
        }
    }
}
