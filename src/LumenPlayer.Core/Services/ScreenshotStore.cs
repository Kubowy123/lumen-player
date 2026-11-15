using LumenPlayer.Core.Models;

namespace LumenPlayer.Core.Services;

public sealed class ScreenshotStore
{
    private readonly string _path;
    private readonly IAppLogger _logger;
    private readonly object _sync = new();
    private readonly List<ScreenshotEntry> _entries;
    private const int MaxEntries = 1000;

    public ScreenshotStore(string path, IAppLogger logger)
    {
        _path = path;
        _logger = logger;
        _entries = JsonFileStore.Load(path, new List<ScreenshotEntry>(), logger);
        Prune();
    }

    public IReadOnlyList<ScreenshotEntry> GetEntries()
    {
        lock (_sync)
        {
            return _entries.OrderByDescending(e => e.CreatedUtc).ToList();
        }
    }

    public void Add(ScreenshotEntry entry)
    {
        lock (_sync)
        {
            _entries.RemoveAll(e => string.Equals(e.FilePath, entry.FilePath, StringComparison.OrdinalIgnoreCase));
            _entries.Add(entry);
            Prune();
            JsonFileStore.Save(_path, _entries, _logger);
        }
    }

    public void Remove(string filePath)
    {
        lock (_sync)
        {
            _entries.RemoveAll(e => string.Equals(e.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
            JsonFileStore.Save(_path, _entries, _logger);
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _entries.Clear();
            JsonFileStore.Save(_path, _entries, _logger);
        }
    }

    private void Prune()
    {
        if (_entries.Count > MaxEntries)
        {
            foreach (var entry in _entries.OrderBy(e => e.CreatedUtc).Take(_entries.Count - MaxEntries).ToList())
            {
                _entries.Remove(entry);
            }
        }
    }
}
