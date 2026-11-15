namespace LumenPlayer.Engine.Mpv;

public static class MpvLocator
{
    public static string? Find(string? configuredPath = null)
    {
        foreach (var candidate in EnumerateCandidates(configuredPath))
        {
            if (File.Exists(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return null;
    }

    public static IReadOnlyList<string> EnumerateCandidates(string? configuredPath = null)
    {
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            candidates.Add(configuredPath);
        }

        var baseDirectory = AppContext.BaseDirectory;
        candidates.Add(Path.Combine(baseDirectory, "mpv", "mpv.exe"));
        candidates.Add(Path.Combine(baseDirectory, "mpv.exe"));
        candidates.Add(Path.Combine(baseDirectory, "runtime", "mpv", "mpv.exe"));

        var directory = new DirectoryInfo(baseDirectory);
        for (var i = 0; i < 6 && directory is not null; i++, directory = directory.Parent)
        {
            candidates.Add(Path.Combine(directory.FullName, "runtime", "mpv", "mpv.exe"));
            candidates.Add(Path.Combine(directory.FullName, "tools", "mpv.exe"));
        }

        var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var entry in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                candidates.Add(Path.Combine(entry.Trim().Trim('"'), "mpv.exe"));
            }
            catch
            {
                // ignore malformed PATH entry
            }
        }

        return candidates.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
