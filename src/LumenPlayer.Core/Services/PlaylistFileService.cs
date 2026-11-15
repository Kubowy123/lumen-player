using LumenPlayer.Core.Models;

namespace LumenPlayer.Core.Services;

public sealed class CurrentPlaylistState
{
    public List<string> Paths { get; set; } = [];
    public int CurrentIndex { get; set; } = -1;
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

    public void Save(IEnumerable<string> paths, int currentIndex)
    {
        JsonFileStore.Save(_path, new CurrentPlaylistState
        {
            Paths = paths.ToList(),
            CurrentIndex = currentIndex
        }, _logger);
    }
}

internal sealed class PlaylistDocument
{
    public string Name { get; set; } = "Playlista";
    public List<PlaylistDocumentItem> Items { get; set; } = [];
}

internal sealed class PlaylistDocumentItem
{
    public string Path { get; set; } = string.Empty;
    public string? Title { get; set; }
}

public static class PlaylistFileService
{
    public static void Save(string filePath, IEnumerable<PlaylistItem> items)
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
            Name = Path.GetFileNameWithoutExtension(filePath),
            Items = list.Select(i => new PlaylistDocumentItem { Path = i.Path, Title = i.Title }).ToList()
        };
        JsonFileStore.Save(filePath, document);
    }

    public static IReadOnlyList<PlaylistItem> Load(string filePath)
    {
        var extension = Path.GetExtension(filePath);
        if (extension.Equals(".m3u", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".m3u8", StringComparison.OrdinalIgnoreCase))
        {
            return LoadM3u(filePath);
        }

        var document = JsonFileStore.Load(filePath, new PlaylistDocument());
        var directory = Path.GetDirectoryName(Path.GetFullPath(filePath)) ?? string.Empty;
        return document.Items
            .Where(i => !string.IsNullOrWhiteSpace(i.Path))
            .Select(i => new PlaylistItem
            {
                Path = ResolvePath(directory, i.Path),
                Title = i.Title,
                IsMissing = !File.Exists(ResolvePath(directory, i.Path))
            })
            .ToList();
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
