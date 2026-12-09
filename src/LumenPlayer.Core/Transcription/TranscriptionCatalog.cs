using System.Globalization;
using LumenPlayer.Core.Localization;

namespace LumenPlayer.Core.Transcription;

public sealed record TranscriptionLanguage(string Code, string Display)
{
    public bool IsAutomatic => Code == "auto";
    public string DisplayLocalized => LocalizationService.Instance.T(Display);
    public override string ToString() => DisplayLocalized;
}

/// <summary>Języki obsługiwane przez modele wielojęzyczne whisper.cpp.</summary>
public static class TranscriptionLanguageCatalog
{
    public const string AutomaticCode = "auto";

    public static IReadOnlyList<TranscriptionLanguage> All { get; } =
    [
        new("auto", "Automatyczne wykrywanie"),
        new("pl", "polski"),
        new("en", "angielski"),
        new("de", "niemiecki"),
        new("cs", "czeski"),
        new("sk", "słowacki"),
        new("uk", "ukraiński"),
        new("ru", "rosyjski"),
        new("es", "hiszpański"),
        new("fr", "francuski"),
        new("it", "włoski"),
        new("pt", "portugalski"),
        new("nl", "niderlandzki"),
        new("sv", "szwedzki"),
        new("no", "norweski"),
        new("da", "duński"),
        new("fi", "fiński"),
        new("hu", "węgierski"),
        new("ro", "rumuński"),
        new("tr", "turecki"),
        new("el", "grecki"),
        new("he", "hebrajski"),
        new("ar", "arabski"),
        new("hi", "hindi"),
        new("ja", "japoński"),
        new("ko", "koreański"),
        new("zh", "chiński"),
        new("vi", "wietnamski"),
        new("th", "tajski"),
        new("id", "indonezyjski")
    ];

    public static TranscriptionLanguage Find(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return All[0];
        return All.FirstOrDefault(language => string.Equals(language.Code, code, StringComparison.OrdinalIgnoreCase))
               ?? All[0];
    }

    /// <summary>Kod języka dla whisper.cpp (null/pusty = automatycznie).</summary>
    public static string ToWhisperCode(string? code) =>
        string.IsNullOrWhiteSpace(code) || code == AutomaticCode ? AutomaticCode : code.Trim().ToLowerInvariant();

    public static string DisplayName(string? code)
    {
        var language = Find(code);
        return language.IsAutomatic ? LocalizationService.Instance.T("automatycznie") : language.DisplayLocalized;
    }
}

public sealed record TranscriptionModelDefinition(string FileName, string Name, long ApproximateBytes, string DownloadUrl);

public sealed class TranscriptionModelInfo
{
    public required string FileName { get; init; }
    public required string Name { get; init; }
    public required string Path { get; init; }
    public required long SizeBytes { get; init; }
    public required bool IsInstalled { get; init; }
    public required bool IsKnown { get; init; }
    public string? DownloadUrl { get; init; }
    public long? ApproximateBytes { get; init; }

    public string SizeText => IsInstalled
        ? FormatSize(SizeBytes)
        : ApproximateBytes is > 0 ? $"~{FormatSize(ApproximateBytes.Value)}" : LocalizationService.Instance.T("nieznany rozmiar");

    public string Display => $"{LocalizationService.Instance.T(Name)} · {SizeText}" +
                             (IsInstalled ? string.Empty : $" · {LocalizationService.Instance.T("nie pobrano")}");

    public string DisplayLocalized => Display;

    public override string ToString() => Display;

    public string Detail => IsInstalled
        ? Path
        : DownloadUrl is null
            ? LocalizationService.Instance.T("Model nieznany — wskaż plik .bin w folderze modeli.")
            : LocalizationService.Instance.F("Do pobrania: {0}", DownloadUrl);

    public static string FormatSize(long bytes)
    {
        if (bytes <= 0) return "0 MB";
        var megabytes = bytes / (1024.0 * 1024.0);
        return megabytes >= 1024
            ? (megabytes / 1024.0).ToString("0.##", CultureInfo.InvariantCulture) + " GB"
            : megabytes.ToString("0.#", CultureInfo.InvariantCulture) + " MB";
    }
}

/// <summary>Lista znanych modeli whisper.cpp i skanowanie katalogu modeli.</summary>
public static class TranscriptionModelCatalog
{
    public const string DefaultFileName = "ggml-base.bin";
    private const string BaseUrl = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/";

    public static IReadOnlyList<TranscriptionModelDefinition> Known { get; } =
    [
        new("ggml-tiny.bin", "Tiny (wielojęzyczny)", 77_700_000, BaseUrl + "ggml-tiny.bin"),
        new("ggml-base.bin", "Base (wielojęzyczny)", 147_951_465, BaseUrl + "ggml-base.bin"),
        new("ggml-small.bin", "Small (wielojęzyczny)", 487_601_967, BaseUrl + "ggml-small.bin"),
        new("ggml-medium.bin", "Medium (wielojęzyczny)", 1_533_763_059, BaseUrl + "ggml-medium.bin"),
        new("ggml-large-v3.bin", "Large v3 (wielojęzyczny)", 3_094_623_691, BaseUrl + "ggml-large-v3.bin"),
        new("ggml-large-v3-turbo.bin", "Large v3 Turbo (wielojęzyczny)", 1_624_555_275, BaseUrl + "ggml-large-v3-turbo.bin")
    ];

    public static IReadOnlyList<TranscriptionModelInfo> Discover(string directory, params string[] additionalDirectories)
    {
        var directories = new List<string>();
        var seenDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var candidate in new[] { directory }.Concat(additionalDirectories ?? []))
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            string full;
            try
            {
                full = System.IO.Path.GetFullPath(candidate);
            }
            catch
            {
                continue;
            }

            if (seenDirectories.Add(full))
            {
                directories.Add(full);
            }
        }

        if (directories.Count == 0)
        {
            directories.Add(directory);
        }

        var result = new List<TranscriptionModelInfo>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var definition in Known)
        {
            string? foundPath = null;
            long foundSize = 0;
            foreach (var candidateDirectory in directories)
            {
                var path = System.IO.Path.Combine(candidateDirectory, definition.FileName);
                if (!File.Exists(path))
                {
                    continue;
                }

                long size;
                try
                {
                    size = new FileInfo(path).Length;
                }
                catch
                {
                    size = 0;
                }

                if (size > 0)
                {
                    foundPath = path;
                    foundSize = size;
                    break;
                }
            }

            seen.Add(definition.FileName);
            result.Add(new TranscriptionModelInfo
            {
                FileName = definition.FileName,
                Name = definition.Name,
                Path = foundPath ?? System.IO.Path.Combine(directory, definition.FileName),
                SizeBytes = foundSize,
                IsInstalled = foundPath is not null,
                IsKnown = true,
                DownloadUrl = definition.DownloadUrl,
                ApproximateBytes = definition.ApproximateBytes
            });
        }

        foreach (var candidateDirectory in directories)
        {
            if (!Directory.Exists(candidateDirectory))
            {
                continue;
            }

            try
            {
                foreach (var file in Directory.EnumerateFiles(candidateDirectory, "ggml-*.bin", SearchOption.TopDirectoryOnly))
                {
                    var name = System.IO.Path.GetFileName(file);
                    if (!seen.Add(name)) continue;

                    long size = 0;
                    try
                    {
                        size = new FileInfo(file).Length;
                    }
                    catch
                    {
                        size = 0;
                    }

                    result.Add(new TranscriptionModelInfo
                    {
                        FileName = name,
                        Name = System.IO.Path.GetFileNameWithoutExtension(name),
                        Path = file,
                        SizeBytes = size,
                        IsInstalled = size > 0,
                        IsKnown = false
                    });
                }
            }
            catch
            {
                // Katalog może być chwilowo niedostępny — zwracamy pozostałe pozycje.
            }
        }

        return result;
    }

    public static string ResolveDirectory(string? configuredDirectory, string defaultDirectory) =>
        string.IsNullOrWhiteSpace(configuredDirectory)
            ? defaultDirectory
            : Environment.ExpandEnvironmentVariables(configuredDirectory.Trim());
}
