using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;

namespace LumenPlayer.Tests;

public sealed class PlaylistNavigatorTests
{
    [Fact]
    public void Next_Sequential_MovesForward()
    {
        Assert.Equal(2, PlaylistNavigator.GetNextIndex(1, 4, RepeatMode.None, shuffle: false));
    }

    [Fact]
    public void Next_AtEnd_WithoutRepeat_Stops()
    {
        Assert.Null(PlaylistNavigator.GetNextIndex(3, 4, RepeatMode.None, shuffle: false));
    }

    [Fact]
    public void Next_AtEnd_WithRepeatAll_Wraps()
    {
        Assert.Equal(0, PlaylistNavigator.GetNextIndex(3, 4, RepeatMode.All, shuffle: false));
    }

    [Fact]
    public void Next_Manual_IsNotBlockedByRepeatOne()
    {
        Assert.Equal(2, PlaylistNavigator.GetNextIndex(1, 4, RepeatMode.One, shuffle: false));
    }

    [Fact]
    public void Previous_AtStart_WithoutRepeat_Stops()
    {
        Assert.Null(PlaylistNavigator.GetPreviousIndex(0, 4, RepeatMode.None, shuffle: false));
    }

    [Fact]
    public void Previous_AtStart_WithRepeatAll_Wraps()
    {
        Assert.Equal(3, PlaylistNavigator.GetPreviousIndex(0, 4, RepeatMode.All, shuffle: false));
    }

    [Fact]
    public void Previous_Manual_IsNotBlockedByRepeatOne()
    {
        Assert.Equal(0, PlaylistNavigator.GetPreviousIndex(1, 4, RepeatMode.One, shuffle: false));
    }

    [Fact]
    public void AutoAdvance_RepeatOne_ReturnsCurrent()
    {
        Assert.Equal(2, PlaylistNavigator.GetAutoAdvanceIndex(2, 4, RepeatMode.One, shuffle: false));
    }

    [Fact]
    public void AutoAdvance_AtEnd_WithoutRepeat_Stops()
    {
        Assert.Null(PlaylistNavigator.GetAutoAdvanceIndex(3, 4, RepeatMode.None, shuffle: false));
    }

    [Fact]
    public void ShuffleNext_NeverReturnsCurrentWhenAlternativesExist()
    {
        var random = new Random(12345);
        for (var i = 0; i < 50; i++)
        {
            var next = PlaylistNavigator.GetNextIndex(2, 5, RepeatMode.None, shuffle: true, random);
            Assert.NotNull(next);
            Assert.NotEqual(2, next);
            Assert.InRange(next!.Value, 0, 4);
        }
    }

    [Fact]
    public void EmptyPlaylist_ReturnsNull()
    {
        Assert.Null(PlaylistNavigator.GetNextIndex(0, 0, RepeatMode.All, shuffle: false));
        Assert.Null(PlaylistNavigator.GetPreviousIndex(0, 0, RepeatMode.All, shuffle: false));
        Assert.Null(PlaylistNavigator.GetAutoAdvanceIndex(0, 0, RepeatMode.All, shuffle: false));
    }
}

public sealed class PlaybackHistoryTests
{
    private static string P(string name) => $@"C:\media\{name}.mp4";

    [Fact]
    public void Record_AppendsAndTracksPosition()
    {
        var history = new PlaybackHistory();
        history.Reset(P("a"));
        history.Record(P("b"));

        Assert.Equal(2, history.Count);
        Assert.Equal(P("b"), history.Current);
        Assert.True(history.CanGoBack);
        Assert.False(history.CanGoForward);
    }

    [Fact]
    public void Record_SamePath_DoesNotDuplicate()
    {
        var history = new PlaybackHistory();
        history.Reset(P("a"));
        history.Record(P("a"));

        Assert.Single(history.Entries);
    }

    [Fact]
    public void Record_AfterGoingBack_TrimsFuture()
    {
        var history = new PlaybackHistory();
        history.Reset(P("a"));
        history.Record(P("b"));
        history.Record(P("c"));

        Assert.Equal(P("b"), history.MoveBack());
        history.Record(P("d"));

        Assert.Equal([P("a"), P("b"), P("d")], history.Entries);
        Assert.Equal(P("d"), history.Current);
        Assert.False(history.CanGoForward);
    }

    [Fact]
    public void MoveBackAndForward_WalkHistory()
    {
        var history = new PlaybackHistory();
        history.Reset(P("a"));
        history.Record(P("b"));
        history.Record(P("c"));

        Assert.Equal(P("b"), history.MoveBack());
        Assert.Equal(P("a"), history.MoveBack());
        Assert.Null(history.MoveBack());

        Assert.Equal(P("b"), history.MoveForward());
        Assert.Equal(P("c"), history.MoveForward());
        Assert.Null(history.MoveForward());
    }

    [Fact]
    public void Remove_KeepsCurrentNeighbour()
    {
        var history = new PlaybackHistory();
        history.Reset(P("a"));
        history.Record(P("b"));
        history.Record(P("c"));

        history.Remove(P("b"));

        Assert.Equal([P("a"), P("c")], history.Entries);
        Assert.Equal(P("c"), history.Current);
    }

    [Fact]
    public void Prune_RemovesUnavailableAndKeepsCurrent()
    {
        var history = new PlaybackHistory();
        history.Reset(P("a"));
        history.Record(P("b"));
        history.Record(P("c"));

        history.Prune(path => path != P("b"));

        Assert.Equal([P("a"), P("c")], history.Entries);
        Assert.Equal(P("c"), history.Current);
    }

    [Fact]
    public void Recent_ReturnsNewestFirst()
    {
        var history = new PlaybackHistory();
        history.Reset(P("a"));
        history.Record(P("b"));
        history.Record(P("c"));

        Assert.Equal([P("c"), P("b"), P("a")], history.Recent(3));
        Assert.Equal([P("c"), P("b")], history.Recent(2));
    }

    [Fact]
    public void Reset_WithoutPath_ClearsState()
    {
        var history = new PlaybackHistory();
        history.Reset(P("a"));
        history.Record(P("b"));
        history.Reset();

        Assert.Equal(0, history.Count);
        Assert.Null(history.Current);
        Assert.False(history.CanGoBack);
        Assert.False(history.CanGoForward);
    }
}

public sealed class ShuffleQueueTests
{
    private static string P(string name) => $@"C:\media\{name}.mp4";

    [Fact]
    public void Reset_ExcludesCurrentAndEmptiesSingleItemPlaylist()
    {
        var queue = new ShuffleQueue(new Random(1));
        queue.Reset([P("a")], excluding: P("a"));

        Assert.Equal(0, queue.Count);
        Assert.False(queue.TryTake(out _));
    }

    [Fact]
    public void TryTake_DoesNotRepeatUntilExhausted()
    {
        var paths = new[] { P("a"), P("b"), P("c"), P("d") };
        var queue = new ShuffleQueue(new Random(7));
        queue.Reset(paths, excluding: P("a"));

        var taken = new List<string?>();
        while (queue.TryTake(out var path))
        {
            taken.Add(path);
        }

        Assert.Equal(paths.Length - 1, taken.Count);
        Assert.Equal(taken.Count, taken.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.DoesNotContain(P("a"), taken);
    }

    [Fact]
    public void Sync_RemovesDeletedAndAddsNew()
    {
        var queue = new ShuffleQueue(new Random(3));
        queue.Reset([P("a"), P("b"), P("c")], excluding: P("a"));

        queue.Sync([P("a"), P("c"), P("d")], current: P("a"));

        Assert.False(queue.Contains(P("b")));
        Assert.True(queue.Contains(P("c")));
        Assert.True(queue.Contains(P("d")));
        Assert.False(queue.Contains(P("a")));
    }

    [Fact]
    public void Sync_DoesNotReAddAlreadyDrawnItem()
    {
        var queue = new ShuffleQueue(new Random(4));
        queue.Reset([P("a"), P("b"), P("c")], excluding: P("a"));

        Assert.True(queue.TryTake(out var drawn));
        queue.Sync([P("a"), P("b"), P("c")], current: P("b"));

        Assert.False(queue.Contains(drawn));
    }

    [Fact]
    public void Remove_IsCaseInsensitive()
    {
        var queue = new ShuffleQueue(new Random(5));
        queue.Reset([P("a"), P("b")], excluding: P("a"));

        Assert.True(queue.Remove(P("B")));
        Assert.Equal(0, queue.Count);
    }
}
