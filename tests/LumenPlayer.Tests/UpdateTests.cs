using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LumenPlayer.Core.Models;
using LumenPlayer.Core.Services;

namespace LumenPlayer.Tests;

public sealed class AppVersionTests
{
    [Theory]
    [InlineData("26.2.3", 26, 2, 3)]
    [InlineData("v26.2.3", 26, 2, 3)]
    [InlineData("LumenPlayer-26.2.3-auto-aktualizacje-Setup.exe", 26, 2, 3)]
    [InlineData("release 26.12.7 (stable)", 26, 12, 7)]
    public void TryParse_ReadsYearUpdateFix(string text, int year, int update, int fix)
    {
        Assert.True(AppVersion.TryParse(text, out var version));
        Assert.Equal(new AppVersion(year, update, fix), version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("26.2")]
    [InlineData("v1.0")]
    [InlineData("brak wersji")]
    public void TryParse_RejectsInvalidText(string text)
    {
        Assert.False(AppVersion.TryParse(text, out _));
    }

    [Fact]
    public void Comparison_UsesNumericParts()
    {
        Assert.True(AppVersion.Parse("26.2.3") > AppVersion.Parse("26.2.2"));
        Assert.True(AppVersion.Parse("26.10.0") > AppVersion.Parse("26.9.9"));
        Assert.True(AppVersion.Parse("27.0.0") > AppVersion.Parse("26.99.99"));
        Assert.Equal(0, AppVersion.Parse("26.2.3").CompareTo(AppVersion.Parse("v26.2.3")));
    }
}

public sealed class GitHubReleaseParserTests
{
    private const string InstallerName = "LumenPlayer-26.2.3-auto-aktualizacje-Setup.exe";
    private const string InstallerUrl = "https://example.test/download/setup.exe";
    private const string ChecksumsUrl = "https://example.test/download/SHA256.txt";

    private static readonly string ReleaseJson = $$"""
        {
          "tag_name": "v26.2.3",
          "name": "Lumen Player 26.2.3",
          "body": "Najważniejsze zmiany",
          "html_url": "https://github.com/Kubowy123/lumen-player/releases/tag/v26.2.3",
          "draft": false,
          "prerelease": false,
          "assets": [
            {
              "name": "{{InstallerName}}",
              "browser_download_url": "{{InstallerUrl}}",
              "size": 123456
            },
            {
              "name": "SHA256.txt",
              "browser_download_url": "{{ChecksumsUrl}}",
              "size": 96
            }
          ]
        }
        """;

    [Fact]
    public void ParseLatest_ReadsReleaseAndAssets()
    {
        var release = GitHubReleaseParser.ParseLatest(ReleaseJson);

        Assert.NotNull(release);
        Assert.Equal(new AppVersion(26, 2, 3), release.Version);
        Assert.Equal("v26.2.3", release.TagName);
        Assert.Equal("Najważniejsze zmiany", release.Notes);
        Assert.Equal(InstallerName, release.Installer.Name);
        Assert.Equal(123456, release.Installer.Size);
        Assert.Equal(InstallerUrl, release.Installer.DownloadUrl.ToString());
        Assert.Equal(ChecksumsUrl, release.Checksums?.DownloadUrl.ToString());
    }

    [Fact]
    public void ParseLatest_IgnoresDraftAndPrerelease()
    {
        var draft = ReleaseJson.Replace("\"draft\": false", "\"draft\": true");
        var prerelease = ReleaseJson.Replace("\"prerelease\": false", "\"prerelease\": true");

        Assert.Null(GitHubReleaseParser.ParseLatest(draft));
        Assert.Null(GitHubReleaseParser.ParseLatest(prerelease));
    }

    [Fact]
    public void ParseLatest_PicksNewestInstaller()
    {
        const string json = """
            {
              "tag_name": "v26.3.0",
              "name": "Lumen Player 26.3.0",
              "assets": [
                { "name": "LumenPlayer-26.2.9-stary-Setup.exe", "browser_download_url": "https://example.test/a.exe" },
                { "name": "LumenPlayer-26.3.0-nowy-Setup.exe", "browser_download_url": "https://example.test/b.exe" }
              ]
            }
            """;

        var release = GitHubReleaseParser.ParseLatest(json);

        Assert.NotNull(release);
        Assert.Equal("LumenPlayer-26.3.0-nowy-Setup.exe", release.Installer.Name);
        Assert.Equal(new Uri("https://example.test/b.exe"), release.Installer.DownloadUrl);
    }

    [Fact]
    public void ParseLatest_FallsBackToInstallerVersionWhenTagHasNoVersion()
    {
        const string json = """
            {
              "tag_name": "latest",
              "name": "Najnowsze",
              "assets": [
                { "name": "LumenPlayer-26.4.1-opis-Setup.exe", "browser_download_url": "https://example.test/setup.exe" }
              ]
            }
            """;

        var release = GitHubReleaseParser.ParseLatest(json);

        Assert.NotNull(release);
        Assert.Equal(new AppVersion(26, 4, 1), release.Version);
    }

    [Fact]
    public void ParseLatest_ReturnsNullWithoutInstaller()
    {
        const string json = """
            {
              "tag_name": "v26.3.0",
              "assets": [
                { "name": "source.zip", "browser_download_url": "https://example.test/source.zip" }
              ]
            }
            """;

        Assert.Null(GitHubReleaseParser.ParseLatest(json));
    }
}

public sealed class Sha256TextTests
{
    private const string Hash = "0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF";

    [Fact]
    public void FindHash_MatchesFileName()
    {
        var text = $"{new string('A', 64)}  inny.exe\n{Hash}  LumenPlayer-26.2.3-Setup.exe\n";

        Assert.Equal(Hash, Sha256Text.FindHash(text, "LumenPlayer-26.2.3-Setup.exe"));
        Assert.Null(Sha256Text.FindHash(text, "brak.exe"));
    }

    [Fact]
    public void FindHash_AcceptsBinaryMarkerAndSingleEntry()
    {
        Assert.Equal(Hash, Sha256Text.FindHash($"{Hash} *LumenPlayer-26.2.3-Setup.exe", "LumenPlayer-26.2.3-Setup.exe"));
        Assert.Equal(Hash, Sha256Text.FindHash(Hash, "dowolny.exe"));
    }

    [Fact]
    public void FindHash_RejectsInvalidHash()
    {
        Assert.Null(Sha256Text.FindHash("nieprawidlowa suma  plik.exe", "plik.exe"));
    }
}

public sealed class UpdateServiceTests
{
    private const string InstallerName = "LumenPlayer-26.2.3-auto-aktualizacje-Setup.exe";
    private const string InstallerUrl = "https://example.test/download/setup.exe";
    private const string ChecksumsUrl = "https://example.test/download/SHA256.txt";

    private static readonly byte[] InstallerBytes = Encoding.UTF8.GetBytes("instalator Lumen Player");

    private static string ReleaseJson => $$"""
        {
          "tag_name": "v26.2.3",
          "name": "Lumen Player 26.2.3",
          "assets": [
            { "name": "{{InstallerName}}", "browser_download_url": "{{InstallerUrl}}", "size": {{InstallerBytes.Length}} },
            { "name": "SHA256.txt", "browser_download_url": "{{ChecksumsUrl}}" }
          ]
        }
        """;

    [Fact]
    public async Task CheckForUpdateAsync_ReturnsNewerRelease()
    {
        using var service = CreateService(new AppVersion(26, 2, 2));

        var release = await service.CheckForUpdateAsync();

        Assert.NotNull(release);
        Assert.Equal(new AppVersion(26, 2, 3), release.Version);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ReturnsNullWhenCurrentVersionIsNewerOrEqual()
    {
        using var service = CreateService(new AppVersion(26, 2, 3));

        Assert.Null(await service.CheckForUpdateAsync());
    }

    [Fact]
    public async Task DownloadInstallerAsync_VerifiesChecksumAndReturnsPath()
    {
        var expectedHash = Convert.ToHexString(SHA256.HashData(InstallerBytes));
        using var service = CreateService(new AppVersion(26, 2, 2), expectedHash);
        var release = await service.CheckForUpdateAsync();
        Assert.NotNull(release);

        var path = await service.DownloadInstallerAsync(release);

        try
        {
            Assert.True(File.Exists(path));
            Assert.Equal(Path.GetFileName(InstallerName), Path.GetFileName(path));
            Assert.Equal(InstallerBytes, await File.ReadAllBytesAsync(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task DownloadInstallerAsync_RejectsWrongChecksum()
    {
        using var service = CreateService(new AppVersion(26, 2, 2), new string('0', 64));
        var release = await service.CheckForUpdateAsync();
        Assert.NotNull(release);

        await Assert.ThrowsAsync<InvalidDataException>(() => service.DownloadInstallerAsync(release));
    }

    [Fact]
    public void Settings_EnableAutoCheckByDefaultAndKeepItWhenMissing()
    {
        Assert.True(new AppSettings().AutoCheckForUpdates);

        var settings = JsonSerializer.Deserialize<AppSettings>("{}");

        Assert.NotNull(settings);
        Assert.True(settings.AutoCheckForUpdates);
    }

    private static UpdateService CreateService(AppVersion currentVersion, string? checksum = null)
    {
        var handler = new StubHandler(request =>
        {
            var url = request.RequestUri?.ToString();
            if (url == UpdateService.DefaultReleaseApi.ToString())
            {
                return Json(ReleaseJson);
            }

            if (url == InstallerUrl)
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(InstallerBytes)
                };
            }

            if (url == ChecksumsUrl)
            {
                var text = $"{checksum ?? new string('0', 64)}  {InstallerName}\n";
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(text, Encoding.UTF8, "text/plain")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        return new UpdateService(currentVersion, httpClient: new HttpClient(handler));
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(_responder(request));
    }
}
