using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;

namespace LumenPlayer.Tests;

public sealed class PlaylistFileServiceTests
{
    [Fact]
    public void SaveAndLoadDocument_PreservesSourcesAndLastPosition()
    {
        var directory = CreateTempDirectory();
        try
        {
            var first = CreateFile(directory, "pierwszy.mp4");
            var second = CreateFile(directory, "drugi.mp4");
            var filePath = Path.Combine(directory, "lista.lumenplaylist");
            var items = new[]
            {
                new PlaylistItem { Path = first },
                new PlaylistItem { Path = second }
            };

            PlaylistFileService.Save(
                filePath,
                items,
                "Moja lista",
                [directory],
                currentIndex: 1,
                lastPlayedPath: second);

            var document = PlaylistFileService.LoadDocument(filePath);

            Assert.Equal("Moja lista", document.Name);
            Assert.Equal([directory], document.Sources);
            Assert.Equal(1, document.CurrentIndex);
            Assert.Equal(second, document.LastPlayedPath);
            Assert.Equal(2, document.Items.Count);
            Assert.Equal([first, second], document.Items.Select(i => i.Path));
            Assert.All(document.Items, item => Assert.False(item.IsMissing));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void LoadM3u_InfersCommonSourceDirectory()
    {
        var directory = CreateTempDirectory();
        try
        {
            var first = CreateFile(directory, "pierwszy.mp4");
            var second = CreateFile(directory, "drugi.mp4");
            var filePath = Path.Combine(directory, "lista.m3u");
            File.WriteAllLines(filePath,
            [
                "#EXTM3U",
                Path.GetFileName(first),
                Path.GetFileName(second)
            ]);

            var document = PlaylistFileService.LoadDocument(filePath);

            Assert.Equal(2, document.Items.Count);
            Assert.Equal([directory], document.Sources);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "lumen-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static string CreateFile(string directory, string name)
    {
        var path = Path.Combine(directory, name);
        File.WriteAllText(path, "test");
        return path;
    }
}

public sealed class PlaylistLibraryServiceTests
{
    [Fact]
    public void SaveAndList_ReturnsPlaylistWithMetadata()
    {
        var root = CreateTempDirectory();
        try
        {
            var source = Path.Combine(root, "filmy");
            Directory.CreateDirectory(source);
            var media = Path.Combine(source, "klip.mp4");
            File.WriteAllText(media, "test");

            var library = new PlaylistLibraryService(Path.Combine(root, "playlists"), new NullLogger());
            var path = library.Save("Moja lista", [new PlaylistItem { Path = media }], [source], 0, media);

            var entries = library.List();

            var entry = Assert.Single(entries);
            Assert.Equal("Moja lista", entry.Name);
            Assert.Equal(path, entry.FilePath);
            Assert.Equal(1, entry.ItemCount);
            Assert.True(entry.CanRefresh);
            Assert.Equal([source], entry.Sources);
            Assert.True(library.IsLibraryFile(path));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Import_CopiesExternalPlaylistToLibrary()
    {
        var root = CreateTempDirectory();
        try
        {
            var source = Path.Combine(root, "filmy");
            Directory.CreateDirectory(source);
            var media = Path.Combine(source, "klip.mp4");
            File.WriteAllText(media, "test");

            var external = Path.Combine(root, "zewnetrzna.lumenplaylist");
            PlaylistFileService.Save(external, [new PlaylistItem { Path = media }], "Zewnętrzna", [source]);

            var library = new PlaylistLibraryService(Path.Combine(root, "playlists"), new NullLogger());
            var document = PlaylistFileService.LoadDocument(external);
            var imported = library.Import(external, document);

            Assert.True(library.IsLibraryFile(imported));
            Assert.True(File.Exists(imported));
            Assert.Equal([source], PlaylistFileService.LoadDocument(imported).Sources);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Import_WhenLibraryEntryExists_PreservesLastPlayedPath()
    {
        var root = CreateTempDirectory();
        try
        {
            var source = Path.Combine(root, "filmy");
            Directory.CreateDirectory(source);
            var media = Path.Combine(source, "klip.mp4");
            File.WriteAllText(media, "test");

            var library = new PlaylistLibraryService(Path.Combine(root, "playlists"), new NullLogger());
            library.Save("zewnetrzna", [new PlaylistItem { Path = media }], [source], 0, media);

            // M3U nie przechowuje informacji o ostatniej pozycji.
            var external = Path.Combine(root, "zewnetrzna.m3u");
            File.WriteAllLines(external, ["#EXTM3U", media]);
            var document = PlaylistFileService.LoadDocument(external);

            var imported = library.Import(external, document);
            var reloaded = PlaylistFileService.LoadDocument(imported);

            Assert.Equal(media, reloaded.LastPlayedPath);
            Assert.Equal(0, reloaded.CurrentIndex);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "lumen-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}

public sealed class PlaylistSourceRefresherTests
{
    [Fact]
    public void Refresh_AddsNewFiles_RemovesMissingAndKeepsStrayItems()
    {
        var root = CreateTempDirectory();
        try
        {
            var source = Path.Combine(root, "zrodlo");
            Directory.CreateDirectory(source);
            var existing = CreateFile(source, "istniejacy.mp4");
            var newFile = CreateFile(source, "nowy.mp4");
            var stray = CreateFile(root, "poza-zrodlem.mp4");
            var missing = Path.Combine(source, "brakujacy.mp4");

            var result = PlaylistSourceRefresher.Refresh(
                [
                    new PlaylistItem { Path = existing },
                    new PlaylistItem { Path = missing },
                    new PlaylistItem { Path = stray }
                ],
                [source]);

            Assert.True(result.HasSources);
            Assert.Equal(1, result.Added);
            Assert.Equal(1, result.Removed);

            var paths = result.Items.Select(i => i.Path).ToList();
            Assert.Contains(existing, paths);
            Assert.Contains(newFile, paths);
            Assert.Contains(stray, paths);
            Assert.DoesNotContain(missing, paths);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Refresh_WithoutSources_ReturnsInputUntouched()
    {
        var items = new[] { new PlaylistItem { Path = @"C:\brak\film.mp4" } };

        var result = PlaylistSourceRefresher.Refresh(items, []);

        Assert.False(result.HasSources);
        Assert.Equal(0, result.Added);
        Assert.Equal(0, result.Removed);
        Assert.Equal(items, result.Items);
    }

    private static string CreateTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "lumen-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static string CreateFile(string directory, string name)
    {
        var path = Path.Combine(directory, name);
        File.WriteAllText(path, "test");
        return path;
    }
}

internal sealed class NullLogger : IAppLogger
{
    public string LogDirectory => Path.GetTempPath();
    public void Info(string message) { }
    public void Warn(string message) { }
    public void Error(string message, Exception? exception = null) { }
    public void Mpv(string level, string text) { }
}
