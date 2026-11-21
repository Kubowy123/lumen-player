using LumenPlayer.Core.Models;

namespace LumenPlayer.Core.Services;

public sealed class PlaylistRefreshResult
{
    public IReadOnlyList<PlaylistItem> Items { get; init; } = [];
    public int Added { get; init; }
    public int Removed { get; init; }
    public bool HasSources { get; init; }
}

/// <summary>
/// Odświeża playlistę na podstawie folderów źródłowych: dodaje nowe pliki
/// multimedialne, usuwa pozycje, których pliki już nie istnieją, i zachowuje
/// dotychczasową kolejność.
/// </summary>
public static class PlaylistSourceRefresher
{
    public static PlaylistRefreshResult Refresh(
        IEnumerable<PlaylistItem> current,
        IEnumerable<string>? sources)
    {
        var existing = current.ToList();
        var sourceDirectories = (sources ?? [])
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (sourceDirectories.Count == 0)
        {
            return new PlaylistRefreshResult
            {
                Items = existing,
                HasSources = false
            };
        }

        var discovered = new List<string>();
        foreach (var directory in sourceDirectories)
        {
            discovered.AddRange(MediaFileEnumerator.EnumerateMediaFiles(directory, recursive: true));
        }

        var result = new List<PlaylistItem>(existing.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var removed = 0;

        foreach (var item in existing)
        {
            if (string.IsNullOrWhiteSpace(item.Path) || !File.Exists(item.Path))
            {
                removed++;
                continue;
            }

            var fullPath = Path.GetFullPath(item.Path);
            if (!seen.Add(fullPath))
            {
                removed++;
                continue;
            }

            item.Path = fullPath;
            item.IsMissing = false;
            result.Add(item);
        }

        var added = 0;
        foreach (var path in discovered)
        {
            var fullPath = Path.GetFullPath(path);
            if (!seen.Add(fullPath))
            {
                continue;
            }

            result.Add(new PlaylistItem { Path = fullPath });
            added++;
        }

        return new PlaylistRefreshResult
        {
            Items = result,
            Added = added,
            Removed = removed,
            HasSources = true
        };
    }
}
