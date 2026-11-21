using LumenPlayer.Core.Models;

namespace LumenPlayer.Core.Services;

/// <summary>Pozycja biblioteki playlist widoczna na liście szybkiego przełączania.</summary>
public sealed class PlaylistLibraryEntry
{
    public string Name { get; init; } = "Playlista";
    public string FilePath { get; init; } = string.Empty;
    public IReadOnlyList<string> Sources { get; init; } = [];
    public int ItemCount { get; init; }
    public DateTime UpdatedUtc { get; init; }

    public bool CanRefresh => Sources.Count > 0;

    public override string ToString() => Name;
}

/// <summary>
/// Biblioteka playlist w katalogu danych aplikacji. Pliki są zwykłymi
/// dokumentami <c>.lumenplaylist</c>, więc można je również otwierać ręcznie.
/// </summary>
public sealed class PlaylistLibraryService
{
    public const string Extension = ".lumenplaylist";

    private readonly string _directory;
    private readonly IAppLogger _logger;

    public PlaylistLibraryService(string directory, IAppLogger logger)
    {
        _directory = directory;
        _logger = logger;
    }

    public string Directory => _directory;

    public IReadOnlyList<PlaylistLibraryEntry> List()
    {
        var result = new List<PlaylistLibraryEntry>();
        if (!System.IO.Directory.Exists(_directory))
        {
            return result;
        }

        IEnumerable<string> files;
        try
        {
            files = System.IO.Directory.EnumerateFiles(_directory, "*" + Extension);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się odczytać biblioteki playlist: {ex.Message}");
            return result;
        }

        foreach (var file in files)
        {
            try
            {
                var document = PlaylistFileService.LoadDocument(file);
                result.Add(new PlaylistLibraryEntry
                {
                    Name = string.IsNullOrWhiteSpace(document.Name)
                        ? Path.GetFileNameWithoutExtension(file)
                        : document.Name,
                    FilePath = file,
                    Sources = document.Sources,
                    ItemCount = document.Items.Count,
                    UpdatedUtc = File.GetLastWriteTimeUtc(file)
                });
            }
            catch (Exception ex)
            {
                _logger.Warn($"Nie udało się wczytać playlisty '{Path.GetFileName(file)}': {ex.Message}");
            }
        }

        return result
            .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public string Save(
        string name,
        IEnumerable<PlaylistItem> items,
        IEnumerable<string>? sources,
        int currentIndex = -1,
        string? lastPlayedPath = null)
    {
        System.IO.Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, SanitizeFileName(name) + Extension);
        PlaylistFileService.Save(path, items, name, sources, currentIndex, lastPlayedPath);
        return path;
    }

    /// <summary>Zapisuje playlistę pod niekolidującą nazwą (np. przy automatycznym imporcie folderu).</summary>
    public string SaveUnique(
        string name,
        IEnumerable<PlaylistItem> items,
        IEnumerable<string>? sources,
        int currentIndex = -1,
        string? lastPlayedPath = null)
    {
        System.IO.Directory.CreateDirectory(_directory);
        var baseName = SanitizeFileName(name);
        var path = Path.Combine(_directory, baseName + Extension);
        var counter = 2;
        while (File.Exists(path))
        {
            path = Path.Combine(_directory, $"{baseName} ({counter++}){Extension}");
        }

        PlaylistFileService.Save(path, items, Path.GetFileNameWithoutExtension(path), sources, currentIndex, lastPlayedPath);
        return path;
    }

    /// <summary>Dopisuje/aktualizuje istniejący plik biblioteki.</summary>
    public void SaveToFile(
        string filePath,
        string name,
        IEnumerable<PlaylistItem> items,
        IEnumerable<string>? sources,
        int currentIndex = -1,
        string? lastPlayedPath = null)
    {
        System.IO.Directory.CreateDirectory(_directory);
        PlaylistFileService.Save(filePath, items, name, sources, currentIndex, lastPlayedPath);
    }

    /// <summary>
    /// Kopiuje playlistę spoza biblioteki do katalogu danych aplikacji.
    /// Jeżeli plik już jest w bibliotece, zwraca jego ścieżkę bez zmian.
    /// </summary>
    public string Import(string sourcePath, PlaylistDocumentData document)
    {
        var fullPath = Path.GetFullPath(sourcePath);
        if (IsLibraryFile(fullPath))
        {
            return fullPath;
        }

        var name = string.IsNullOrWhiteSpace(document.Name)
            ? Path.GetFileNameWithoutExtension(fullPath)
            : document.Name;
        System.IO.Directory.CreateDirectory(_directory);
        var target = Path.Combine(_directory, SanitizeFileName(name) + Extension);

        // Zachowaj ostatnio odtwarzany materiał, jeśli nowa wersja playlisty
        // nadal go zawiera (np. przy ponownym otwarciu tego samego M3U).
        if (File.Exists(target))
        {
            var existing = PlaylistFileService.LoadDocument(target);
            var lastPlayed = document.LastPlayedPath;
            if (string.IsNullOrWhiteSpace(lastPlayed) ||
                IndexOfPath(document.Items, lastPlayed) < 0)
            {
                lastPlayed = IndexOfPath(document.Items, existing.LastPlayedPath) >= 0
                    ? existing.LastPlayedPath
                    : null;
            }

            var currentIndex = document.CurrentIndex >= 0
                ? document.CurrentIndex
                : (lastPlayed is not null ? IndexOfPath(document.Items, lastPlayed) : -1);
            var sources = document.Sources.Count > 0 ? document.Sources : existing.Sources;
            PlaylistFileService.Save(target, document.Items, name, sources, currentIndex, lastPlayed);
            return target;
        }

        return Save(name, document.Items, document.Sources, document.CurrentIndex, document.LastPlayedPath);
    }

    private static int IndexOfPath(IReadOnlyList<PlaylistItem> items, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return -1;
        }

        for (var i = 0; i < items.Count; i++)
        {
            if (string.Equals(items[i].Path, path, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    public bool IsLibraryFile(string filePath)
    {
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
            return string.Equals(
                directory?.TrimEnd(Path.DirectorySeparatorChar),
                Path.GetFullPath(_directory).TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public void Delete(string filePath)
    {
        if (!IsLibraryFile(filePath))
        {
            return;
        }

        try
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch (Exception ex)
        {
            _logger.Warn($"Nie udało się usunąć playlisty '{Path.GetFileName(filePath)}': {ex.Message}");
        }
    }

    public static string SanitizeFileName(string? name)
    {
        var value = string.IsNullOrWhiteSpace(name) ? "Playlista" : name.Trim();
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            value = value.Replace(invalid, '_');
        }

        value = value.Trim().TrimEnd('.');
        return string.IsNullOrWhiteSpace(value) ? "Playlista" : value;
    }
}
