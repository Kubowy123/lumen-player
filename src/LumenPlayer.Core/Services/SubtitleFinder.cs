namespace LumenPlayer.Core.Services;

public sealed class ExternalSubtitleCandidate
{
    public required string Path { get; init; }
    public string FileName => System.IO.Path.GetFileName(Path);
    public string? Language { get; init; }
    public bool IsExactMatch { get; init; }

    public string Display => Language is null ? FileName : $"{FileName} [{Language}]";
}

public static class SubtitleFinder
{
    private static readonly string[] SubtitleFolders = ["Subs", "Subtitles", "Napisy", "subs", "subtitles"];

    private static readonly Dictionary<string, string> LanguageMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pl"] = "pol", ["pol"] = "pol", ["polski"] = "pol", ["polish"] = "pol",
        ["en"] = "eng", ["eng"] = "eng", ["english"] = "eng", ["ang"] = "eng",
        ["de"] = "deu", ["deu"] = "deu", ["ger"] = "deu", ["niemiecki"] = "deu",
        ["fr"] = "fra", ["fre"] = "fra", ["fra"] = "fra", ["francuski"] = "fra",
        ["es"] = "spa", ["spa"] = "spa", ["hiszpanski"] = "spa", ["hiszpański"] = "spa",
        ["it"] = "ita", ["ita"] = "ita", ["włoski"] = "ita", ["wl"] = "ita",
        ["ru"] = "rus", ["rus"] = "rus", ["rosyjski"] = "rus",
        ["uk"] = "ukr", ["ukr"] = "ukr", ["ukraiński"] = "ukr",
        ["cz"] = "ces", ["cs"] = "ces", ["cze"] = "ces", ["czeski"] = "ces",
        ["ja"] = "jpn", ["jp"] = "jpn", ["jpn"] = "jpn",
        ["ko"] = "kor", ["kor"] = "kor",
        ["zh"] = "zho", ["chi"] = "zho", ["zho"] = "zho",
        ["forced"] = "wymuszone", ["wymuszone"] = "wymuszone",
        ["sdh"] = "SDH", ["cc"] = "CC"
    };

    public static IReadOnlyList<ExternalSubtitleCandidate> FindExternalCandidates(string mediaPath)
    {
        var result = new List<ExternalSubtitleCandidate>();
        if (string.IsNullOrWhiteSpace(mediaPath))
        {
            return result;
        }

        try
        {
            var fullMediaPath = Path.GetFullPath(mediaPath);
            var mediaDirectory = Path.GetDirectoryName(fullMediaPath);
            if (string.IsNullOrWhiteSpace(mediaDirectory) || !Directory.Exists(mediaDirectory))
            {
                return result;
            }

            var baseName = Path.GetFileNameWithoutExtension(fullMediaPath);
            var directories = new List<string> { mediaDirectory };
            foreach (var sub in SubtitleFolders)
            {
                var candidate = Path.Combine(mediaDirectory, sub);
                if (Directory.Exists(candidate) && !directories.Contains(candidate, StringComparer.OrdinalIgnoreCase))
                {
                    directories.Add(candidate);
                }
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var directory in directories)
            {
                IEnumerable<string> files;
                try
                {
                    files = Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly);
                }
                catch
                {
                    continue;
                }

                foreach (var file in files)
                {
                    var extension = Path.GetExtension(file);
                    if (!SupportedFormats.SubtitleExtensions.Contains(extension))
                    {
                        continue;
                    }

                    var fileName = Path.GetFileNameWithoutExtension(file);
                    var isExact = string.Equals(fileName, baseName, StringComparison.OrdinalIgnoreCase);
                    if (!isExact && !IsNameVariant(fileName, baseName))
                    {
                        continue;
                    }

                    if (!seen.Add(file))
                    {
                        continue;
                    }

                    var suffix = fileName.Length > baseName.Length
                        ? fileName[(baseName.Length + 1)..]
                        : string.Empty;
                    result.Add(new ExternalSubtitleCandidate
                    {
                        Path = file,
                        Language = GuessLanguage(suffix),
                        IsExactMatch = isExact
                    });
                }
            }

            return result
                .OrderByDescending(c => c.IsExactMatch)
                .ThenBy(c => c.FileName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return result;
        }
    }

    private static bool IsNameVariant(string fileName, string baseName)
    {
        if (!fileName.StartsWith(baseName, StringComparison.OrdinalIgnoreCase) || fileName.Length <= baseName.Length)
        {
            return false;
        }

        var separator = fileName[baseName.Length];
        return separator is '.' or ' ' or '_' or '-';
    }

    public static string? GuessLanguage(string? suffix)
    {
        if (string.IsNullOrWhiteSpace(suffix))
        {
            return null;
        }

        foreach (var token in suffix.Split(['.', '_', '-', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            if (LanguageMap.TryGetValue(token, out var language))
            {
                return language;
            }
        }

        return null;
    }
}
