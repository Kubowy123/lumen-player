namespace LumenPlayer.Core.Services;

/// <summary>
/// „Torba losowa”: każdy materiał jest zwracany najwyżej raz, dopóki kolejka
/// się nie wyczerpie. Zapobiega natychmiastowym powtórkom i pozwala odróżnić
/// wyczerpanie playlisty od zapętlenia całej listy.
/// </summary>
public sealed class ShuffleQueue
{
    private readonly List<string> _items = [];
    private readonly HashSet<string> _known = new(StringComparer.OrdinalIgnoreCase);
    private readonly Random _random;

    public ShuffleQueue(Random? random = null)
    {
        _random = random ?? Random.Shared;
    }

    public int Count => _items.Count;
    public IReadOnlyList<string> Items => _items;

    public void Reset(IEnumerable<string> paths, string? excluding = null)
    {
        _items.Clear();
        _known.Clear();
        foreach (var path in paths)
        {
            if (string.IsNullOrWhiteSpace(path)) continue;
            _known.Add(path);
            if (!Same(path, excluding) && !Contains(path))
            {
                _items.Add(path);
            }
        }
    }

    public void Clear()
    {
        _items.Clear();
        _known.Clear();
    }

    /// <summary>
    /// Dopasowuje kolejkę do aktualnej playlisty: usuwa skasowane pozycje,
    /// a nowo dodane dokłada na koniec worka (bez powtarzania już wylosowanych).
    /// </summary>
    public void Sync(IEnumerable<string> paths, string? current)
    {
        var available = new List<string>();
        var availableSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths)
        {
            if (string.IsNullOrWhiteSpace(path)) continue;
            if (availableSet.Add(path)) available.Add(path);
        }

        _items.RemoveAll(item => !availableSet.Contains(item));

        foreach (var path in available)
        {
            if (!_known.Add(path)) continue;
            if (!Same(path, current) && !Contains(path))
            {
                _items.Add(path);
            }
        }

        // Usuń z worka bieżący materiał — nie powinien wypaść jako „następny”.
        Remove(current);
    }

    public bool TryTake(out string? path)
    {
        path = null;
        if (_items.Count == 0) return false;
        var index = _random.Next(_items.Count);
        path = _items[index];
        _items.RemoveAt(index);
        return true;
    }

    public bool Remove(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        var removed = false;
        for (var i = _items.Count - 1; i >= 0; i--)
        {
            if (!Same(_items[i], path)) continue;
            _items.RemoveAt(i);
            removed = true;
        }

        return removed;
    }

    public bool Contains(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        foreach (var item in _items)
        {
            if (Same(item, path)) return true;
        }

        return false;
    }

    private static bool Same(string? a, string? b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
