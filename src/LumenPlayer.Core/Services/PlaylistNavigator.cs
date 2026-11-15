using LumenPlayer.Core.Models;

namespace LumenPlayer.Core.Services;

public static class PlaylistNavigator
{
    public static int? GetNextIndex(int currentIndex, int count, RepeatMode repeatMode, bool shuffle, Random? random = null)
    {
        if (count <= 0) return null;
        if (currentIndex < 0 || currentIndex >= count) return 0;

        if (repeatMode == RepeatMode.One)
        {
            return currentIndex;
        }

        if (shuffle && count > 1)
        {
            random ??= Random.Shared;
            var candidate = random.Next(count - 1);
            return candidate >= currentIndex ? candidate + 1 : candidate;
        }

        if (currentIndex + 1 < count) return currentIndex + 1;
        return repeatMode == RepeatMode.All ? 0 : null;
    }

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

    public static int? GetAutoAdvanceIndex(int currentIndex, int count, RepeatMode repeatMode, bool shuffle, Random? random = null)
    {
        if (count <= 0) return null;
        if (repeatMode == RepeatMode.One) return currentIndex;
        return GetNextIndex(currentIndex, count, repeatMode, shuffle, random);
    }
}
