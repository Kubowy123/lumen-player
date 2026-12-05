using LumenPlayer.Core.Transcription;

namespace LumenPlayer.Tests;

public sealed class PreTranscriptionCacheTests
{
    [Fact]
    public void BuildSubtitlePath_IsDeterministicAndUsesSuffix()
    {
        var directory = Path.Combine(Path.GetTempPath(), "lumen-cache-tests");
        var media = Path.Combine(directory, "Film.2026.mkv");

        var first = PreTranscriptionCache.BuildSubtitlePath(directory, media);
        var second = PreTranscriptionCache.BuildSubtitlePath(directory, media);

        Assert.Equal(first, second);
        Assert.StartsWith("Film.2026.", Path.GetFileName(first));
        Assert.EndsWith(PreTranscriptionCache.Suffix, first);
        Assert.Equal(directory, Path.GetDirectoryName(first));
    }

    [Fact]
    public void BuildSubtitlePath_DistinguishesFilesWithSameName()
    {
        var directory = Path.Combine(Path.GetTempPath(), "lumen-cache-tests");

        var first = PreTranscriptionCache.BuildSubtitlePath(
            directory, Path.Combine(directory, "a", "film.mkv"));
        var second = PreTranscriptionCache.BuildSubtitlePath(
            directory, Path.Combine(directory, "b", "film.mkv"));

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void BuildSubtitlePath_RejectsEmptyArguments()
    {
        Assert.Throws<ArgumentException>(() => PreTranscriptionCache.BuildSubtitlePath("", "film.mkv"));
        Assert.Throws<ArgumentException>(() => PreTranscriptionCache.BuildSubtitlePath("cache", ""));
    }

    [Fact]
    public void IsFresh_RequiresSubtitleNewerThanMedia()
    {
        var directory = CreateTempDirectory();
        try
        {
            var media = Path.Combine(directory, "film.mkv");
            var subtitle = Path.Combine(directory, "film.srt");
            File.WriteAllText(media, "media");
            File.WriteAllText(subtitle, "1\n00:00:00,000 --> 00:00:01,000\nTest\n");

            File.SetLastWriteTimeUtc(media, new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc));
            File.SetLastWriteTimeUtc(subtitle, new DateTime(2026, 1, 1, 11, 0, 0, DateTimeKind.Utc));
            Assert.True(PreTranscriptionCache.IsFresh(subtitle, media));

            File.SetLastWriteTimeUtc(subtitle, new DateTime(2026, 1, 1, 9, 0, 0, DateTimeKind.Utc));
            Assert.False(PreTranscriptionCache.IsFresh(subtitle, media));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void IsFresh_ReturnsFalseForMissingOrTinyFiles()
    {
        var directory = CreateTempDirectory();
        try
        {
            var media = Path.Combine(directory, "film.mkv");
            var subtitle = Path.Combine(directory, "film.srt");
            File.WriteAllText(media, "media");

            Assert.False(PreTranscriptionCache.IsFresh(subtitle, media));

            File.WriteAllText(subtitle, "x");
            Assert.False(PreTranscriptionCache.IsFresh(subtitle, media));

            Assert.False(PreTranscriptionCache.IsFresh(subtitle, Path.Combine(directory, "missing.mkv")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "lumen-cache-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
