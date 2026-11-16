namespace LumenPlayer.Engine.Transcription;

/// <summary>
/// Wyszukuje binarki runtime transkrypcji: obok aplikacji (kopiowane przy
/// budowaniu) oraz w katalogu repozytorium podczas pracy z kodu źródłowego.
/// </summary>
public static class TranscriptionRuntimeLocator
{
    public const string WhisperWorkerRelativePath = @"whisper\lumen-whisper.exe";
    public const string FfmpegRelativePath = @"ffmpeg\ffmpeg.exe";

    public static string? FindWhisperWorker() => Find(WhisperWorkerRelativePath);

    public static string? FindFfmpeg() =>
        Find(FfmpegRelativePath, @"tools\ffmpeg.exe", "ffmpeg.exe") ?? FindOnPath("ffmpeg.exe");

    private static string? Find(string relativePath, params string[] alternatives)
    {
        var candidates = new List<string>(16)
        {
            Path.Combine(AppContext.BaseDirectory, relativePath)
        };

        foreach (var alternative in alternatives)
        {
            candidates.Add(Path.Combine(AppContext.BaseDirectory, alternative));
        }

        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (var depth = 0; depth < 8 && directory is not null; depth++, directory = directory.Parent)
        {
            candidates.Add(Path.Combine(directory.FullName, "runtime", relativePath));
            foreach (var alternative in alternatives)
            {
                candidates.Add(Path.Combine(directory.FullName, alternative));
                candidates.Add(Path.Combine(directory.FullName, "runtime", alternative));
            }
        }

        foreach (var candidate in candidates)
        {
            try
            {
                if (File.Exists(candidate)) return Path.GetFullPath(candidate);
            }
            catch
            {
                // nieprawidłowa ścieżka — pomijamy
            }
        }

        return null;
    }

    private static string? FindOnPath(string fileName)
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(path)) return null;

        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(directory.Trim(), fileName);
                if (File.Exists(candidate)) return Path.GetFullPath(candidate);
            }
            catch
            {
                // pomijamy nieprawidłowe wpisy PATH
            }
        }

        return null;
    }
}
