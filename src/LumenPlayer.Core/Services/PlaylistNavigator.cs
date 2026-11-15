using LumenPlayer.Core.Models;

namespace LumenPlayer.Core.Services;

/// <summary>
/// Decyzje nawigacji po playliście dla trybu sekwencyjnego.
/// Ręczne „następny/poprzedni” nie są blokowane przez <see cref="RepeatMode.One"/> —
/// ten tryb dotyczy wyłącznie automatycznego przejścia po zakończeniu pliku.
/// </summary>
public static class PlaylistNavigator
{
    /// <summary>Ręcznie wybrany następny indeks (bez losowania).</summary>
    public static int? GetNextIndex(int currentIndex, int count, RepeatMode repeatMode, bool shuffle, Random? random = null)
    {
        if (count <= 0) return null;
        if (currentIndex < 0 || currentIndex >= count) return 0;

        if (shuffle && count > 1)
        {
            random ??= Random.Shared;
            var candidate = random.Next(count - 1);
            return candidate >= currentIndex ? candidate + 1 : candidate;
        }

        if (currentIndex + 1 < count) return currentIndex + 1;
        return repeatMode == RepeatMode.All ? 0 : null;
    }

    /// <summary>Ręcznie wybrany poprzedni indeks.</summary>
    public static int? GetPreviousIndex(int currentIndex, int count, RepeatMode repeatMode, bool shuffle, Random? random = null)
    {
        if (count <= 0) return null;
        if (currentIndex < 0 || currentIndex >= count) return count - 1;

        if (shuffle && count > 1)
        {
            random ??= Random.Shared;
            var candidate = random.Next(count - 1);
            return candidate >= currentIndex ? candidate + 1 : candidate;
        }

        if (currentIndex > 0) return currentIndex - 1;
        return repeatMode == RepeatMode.All ? count - 1 : null;
    }

    /// <summary>
    /// Indeks po automatycznym zakończeniu pliku. W trybie „jeden plik” zwraca
    /// bieżący indeks (wywołujący powinien powtórzyć ten sam materiał).
    /// </summary>
    public static int? GetAutoAdvanceIndex(int currentIndex, int count, RepeatMode repeatMode, bool shuffle, Random? random = null)
    {
        if (count <= 0) return null;
        if (currentIndex < 0 || currentIndex >= count) return 0;
        if (repeatMode == RepeatMode.One) return currentIndex;
        return GetNextIndex(currentIndex, count, repeatMode, shuffle, random);
    }
}
