namespace LumenPlayer.Core.Services;

/// <summary>
/// Historia odtwarzania w obrębie sesji (ścieżki plików). Używana przez tryb
/// losowy, aby „poprzedni” wracał do faktycznie wcześniej odtwarzanego materiału,
/// a „następny” potrafił wrócić do pozycji, z której cofnięto się historią.
/// </summary>
public sealed class PlaybackHistory
{
    private const int MaxEntries = 200;
    private readonly List<string> _entries = [];
    private int _position = -1;

    public IReadOnlyList<string> Entries => _entries;
    public int Count => _entries.Count;
    public int Position => _position;
    public bool CanGoBack => _position > 0;
    public bool CanGoForward => _position >= 0 && _position + 1 < _entries.Count;

    public string? Current =>
        _position >= 0 && _position < _entries.Count ? _entries[_position] : null;

    public void Reset(string? currentPath = null)
    {
        _entries.Clear();
        _position = -1;
        if (!string.IsNullOrWhiteSpace(currentPath))
        {
            _entries.Add(currentPath);
            _position = 0;
        }
    }

    /// <summary>
    /// Dopisuje materiał do historii. Nowy wpis obcina „przyszłość” (materiały,
    /// do których użytkownik mógłby wrócić przyciskiem następny).
    /// </summary>
    public void Record(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        if (_position >= 0 && Same(Current, path))
        {
            return;
        }

        if (_position + 1 < _entries.Count)
        {
            _entries.RemoveRange(_position + 1, _entries.Count - _position - 1);
        }

        _entries.Add(path);
        _position = _entries.Count - 1;

        if (_entries.Count > MaxEntries)
        {
            var remove = _entries.Count - MaxEntries;
            _entries.RemoveRange(0, remove);
            _position -= remove;
        }
    }

    public string? MoveBack()
    {
        if (!CanGoBack) return null;
        _position--;
        return _entries[_position];
    }

    public string? MoveForward()
    {
        if (!CanGoForward) return null;
        _position++;
        return _entries[_position];
    }

    /// <summary>Ostatnio odtwarzane ścieżki (bez przyszłości) na potrzeby losowania.</summary>
    public IReadOnlyList<string> Recent(int count)
    {
        if (count <= 0 || _position < 0) return [];
        var start = Math.Max(0, _position - count + 1);
        var result = new List<string>(_position - start + 1);
        for (var i = start; i <= _position; i++)
        {
            result.Add(_entries[i]);
        }

        result.Reverse();
        return result;
    }

    public void Remove(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        var current = Current;
        var removedBefore = 0;
        for (var i = _entries.Count - 1; i >= 0; i--)
        {
            if (!Same(_entries[i], path)) continue;
            if (i < _position) removedBefore++;
            _entries.RemoveAt(i);
        }

        _position -= removedBefore;
        if (_entries.Count == 0)
        {
            _position = -1;
            return;
        }

        if (_position < 0) _position = 0;
        if (_position >= _entries.Count) _position = _entries.Count - 1;

        // Jeśli usunięto bieżący wpis, pozostajemy przy najbliższym sąsiedzie.
        if (current is not null && Same(current, path) && _position >= _entries.Count)
        {
            _position = _entries.Count - 1;
        }
    }

    /// <summary>Usuwa wpisy, których nie ma już na playliście.</summary>
    public void Prune(Func<string, bool> isAvailable)
    {
        if (_entries.Count == 0) return;
        var current = Current;
        var removedBefore = 0;
        for (var i = _entries.Count - 1; i >= 0; i--)
        {
            if (isAvailable(_entries[i])) continue;
            if (i < _position) removedBefore++;
            _entries.RemoveAt(i);
        }

        _position -= removedBefore;
        if (_entries.Count == 0)
        {
            _position = -1;
            return;
        }

        if (_position < 0) _position = 0;
        if (_position >= _entries.Count) _position = _entries.Count - 1;

        // Zachowaj bieżący materiał, jeśli nadal istnieje, o ile to możliwe.
        if (current is not null && isAvailable(current))
        {
            var index = FindIndex(current);
            if (index >= 0) _position = index;
        }
    }

    public bool Contains(string path) => FindIndex(path) >= 0;

    private int FindIndex(string path)
    {
        for (var i = 0; i < _entries.Count; i++)
        {
            if (Same(_entries[i], path)) return i;
        }

        return -1;
    }

    private static bool Same(string? a, string? b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
