using LumenPlayer.Core.Models;

namespace LumenPlayer.Core.Services;

public sealed class CurrentPlaylistState
{
    public List<string> Paths { get; set; } = [];
    public int CurrentIndex { get; set; } = -1;
    public string? PlaylistPath { get; set; }
    public string? PlaylistName { get; set; }
    public List<string> Sources { get; set; } = [];
    public string? LastPlayedPath { get; set; }
}

public sealed class CurrentPlaylistStore
{
    private readonly string _path;
    private readonly IAppLogger _logger;

    public CurrentPlaylistStore(string path, IAppLogger logger)
    {
        _path = path;
        _logger = logger;
    }

    public CurrentPlaylistState Load() => JsonFileStore.Load(_path, new CurrentPlaylistState(), _logger);

    public void Save(CurrentPlaylistState state) => JsonFileStore.Save(_path, state, _logger);

    public void Save(IEnumerable<string> paths, int currentIndex) =>
        Save(new CurrentPlaylistState
        {
            Paths = paths.ToList(),
            CurrentIndex = currentIndex
        });
}

internal sealed class PlaylistDocument
{
    public string Name { get; set; } = "Playlista";
    public List<string> Sources { get; set; } = [];
    public int CurrentIndex { get; set; } = -1;
    public string? LastPlayedPath { get; set; }
    public List<PlaylistDocumentItem> Items { get; set; } = [];
}

internal sealed class PlaylistDocumentItem
{
    public string Path { get; set; } = string.Empty;
    public string? Title { get; set; }
}

/// <summary>Wczytana playlista wraz z informacjami o źródle i ostatniej pozycji.</summary>
public sealed class PlaylistDocumentData
{
    public string Name { get; set; } = "Playlista";
    public List<string> Sources { get; set; } = [];
    public List<PlaylistItem> Items { get; set; } = [];
    public int CurrentIndex { get; set; } = -1;
    public string? LastPlayedPath { get; set; }
}

public static class PlaylistFileService
{
    public static void Save(
        string filePath,
        IEnumerable<PlaylistItem> items,
        string? name = null,
        IEnumerable<string>? sources = null,
        int currentIndex = -1,
        string? lastPlayedPath = null)
    {
        var list = items.ToList();
        var extension = Path.GetExtension(filePath);
        if (extension.Equals(".m3u", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".m3u8", StringComparison.OrdinalIgnoreCase))
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(filePath)) ?? string.Empty;
            using var writer = new StreamWriter(filePath, false, new System.Text.UTF8Encoding(true));
            writer.WriteLine("#EXTM3U");
            foreach (var item in list)
            {
                writer.WriteLine($"#EXTINF:-1,{item.DisplayTitle}");
                writer.WriteLine(GetRelativePath(directory, item.Path));
            }
            return;
        }

        var document = new PlaylistDocument
        {
            Name = string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(filePath) : name,
            Sources = NormalizeSources(sources),
            CurrentIndex = currentIndex,
            LastPlayedPath = lastPlayedPath,
            Items = list.Select(i => new PlaylistDocumentItem { Path = i.Path, Title = i.Title }).ToList()
        };
        JsonFileStore.Save(filePath, document);
    }

    public static IReadOnlyList<PlaylistItem> Load(string filePath) => LoadDocument(filePath).Items;

    public static PlaylistDocumentData LoadDocument(string filePath)
    {
        var extension = Path.GetExtension(filePath);
        if (extension.Equals(".m3u", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".m3u8", StringComparison.OrdinalIgnoreCase))
        {
            var m3uItems = LoadM3u(filePath);
            return new PlaylistDocumentData
            {
                Name = Path.GetFileNameWithoutExtension(filePath),
                Sources = InferSources(m3uItems),
                Items = m3uItems
            };
        }

        var document = JsonFileStore.Load(filePath, new PlaylistDocument());
        var directory = Path.GetDirectoryName(Path.GetFullPath(filePath)) ?? string.Empty;
        var items = (document.Items ?? [])
            .Where(i => !string.IsNullOrWhiteSpace(i.Path))
            .Select(i =>
            {
                var resolved = ResolvePath(directory, i.Path);
                return new PlaylistItem
                {
                    Path = resolved,
                    Title = i.Title,
                    IsMissing = !File.Exists(resolved)
                };
            })
            .ToList();

        var sources = NormalizeSources(document.Sources);
        if (sources.Count == 0)
        {
            sources = InferSources(items);
        }

        return new PlaylistDocumentData
        {
            Name = string.IsNullOrWhiteSpace(document.Name)
                ? Path.GetFileNameWithoutExtension(filePath)
                : document.Name,
            Sources = sources,
            Items = items,
            CurrentIndex = document.CurrentIndex,
            LastPlayedPath = document.LastPlayedPath
        };
    }

    private static List<PlaylistItem> LoadM3u(string filePath)
    {
        var result = new List<PlaylistItem>();
        var directory = Path.GetDirectoryName(Path.GetFullPath(filePath)) ?? string.Empty;
        string? pendingTitle = null;
        foreach (var rawLine in File.ReadLines(filePath))
        {
            var line = rawLine.Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith("#EXTINF:", StringComparison.OrdinalIgnoreCase))
            {
                var comma = line.IndexOf(',');
                pendingTitle = comma >= 0 && comma + 1 < line.Length ? line[(comma + 1)..].Trim() : null;
                continue;
            }

            if (line.StartsWith('#')) continue;
            var resolved = ResolvePath(directory, line);
            result.Add(new PlaylistItem
            {
                Path = resolved,
                Title = pendingTitle,
                IsMissing = !File.Exists(resolved)
            });
            pendingTitle = null;
        }

        return result;
    }

    private static List<string> NormalizeSources(IEnumerable<string>? sources)
    {
        if (sources is null)
        {
            return [];
        }

        var result = new List<string>();
        foreach (var source in sources)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                continue;
            }

            var fullPath = Path.GetFullPath(source);
            if (!result.Contains(fullPath, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(fullPath);
            }
        }

        return result;
    }

    /// <summary>
    /// Wyznacza wspólny katalog pozycji playlisty (używane m.in. dla M3U, które
    /// nie przechowują informacji o folderze źródłowym).
    /// </summary>
    private static List<string> InferSources(IReadOnlyList<PlaylistItem> items)
    {
        var directories = items
            .Select(i => Path.GetDirectoryName(Path.GetFullPath(i.Path)))
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Select(d => d!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (directories.Count == 0)
        {
            return [];
        }

        var candidate = directories[0];
        while (!directories.All(d => IsInsideDirectory(d, candidate)))
        {
            var parent = Path.GetDirectoryName(candidate);
            if (string.IsNullOrWhiteSpace(parent))
            {
                return [];
            }

            candidate = parent;
        }

        // Nie proponuj całego dysku jako źródła — skanowanie byłoby zbyt szerokie.
        return string.Equals(candidate, Path.GetPathRoot(candidate), StringComparison.OrdinalIgnoreCase)
            ? []
            : [candidate];
    }

    private static bool IsInsideDirectory(string path, string directory)
    {
        if (string.Equals(path, directory, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var prefix = directory.EndsWith(Path.DirectorySeparatorChar)
            ? directory
            : directory + Path.DirectorySeparatorChar;
        return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private static string ResolvePath(string baseDirectory, string path)
    {
        var normalized = path.Replace('/', Path.DirectorySeparatorChar);
        return Path.IsPathRooted(normalized) ? normalized : Path.GetFullPath(Path.Combine(baseDirectory, normalized));
    }

    private static string GetRelativePath(string baseDirectory, string path)
    {
        try
        {
            return Path.GetRelativePath(baseDirectory, path).Replace(Path.DirectorySeparatorChar, '/');
        }
        catch
        {
            return path;
        }
    }
}
