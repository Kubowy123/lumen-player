using LumenPlayer.Core.Transcription;

namespace LumenPlayer.Tests;

public sealed class TranscriptionModelCatalogTests
{
    [Fact]
    public void Discover_FindsModelBundledWithInstallation()
    {
        var root = CreateRoot();
        var primary = Path.Combine(root, "appdata", "models");
        var bundled = Path.Combine(root, "install", "models");
        Directory.CreateDirectory(primary);
        Directory.CreateDirectory(bundled);

        try
        {
            var modelPath = Path.Combine(bundled, TranscriptionModelCatalog.DefaultFileName);
            File.WriteAllBytes(modelPath, new byte[1024]);

            var models = TranscriptionModelCatalog.Discover(primary, bundled);
            var model = models.Single(item => item.FileName == TranscriptionModelCatalog.DefaultFileName);

            Assert.True(model.IsInstalled);
            Assert.Equal(1024, model.SizeBytes);
            Assert.Equal(Path.GetFullPath(modelPath), Path.GetFullPath(model.Path));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Discover_PrefersModelFromUserDirectory()
    {
        var root = CreateRoot();
        var primary = Path.Combine(root, "appdata", "models");
        var bundled = Path.Combine(root, "install", "models");
        Directory.CreateDirectory(primary);
        Directory.CreateDirectory(bundled);

        try
        {
            var userModel = Path.Combine(primary, TranscriptionModelCatalog.DefaultFileName);
            var bundledModel = Path.Combine(bundled, TranscriptionModelCatalog.DefaultFileName);
            File.WriteAllBytes(userModel, new byte[2048]);
            File.WriteAllBytes(bundledModel, new byte[1024]);

            var models = TranscriptionModelCatalog.Discover(primary, bundled);
            var model = models.Single(item => item.FileName == TranscriptionModelCatalog.DefaultFileName);

            Assert.Equal(2048, model.SizeBytes);
            Assert.Equal(Path.GetFullPath(userModel), Path.GetFullPath(model.Path));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Discover_ListsUnknownModelsFromBothDirectoriesWithoutDuplicates()
    {
        var root = CreateRoot();
        var primary = Path.Combine(root, "appdata", "models");
        var bundled = Path.Combine(root, "install", "models");
        Directory.CreateDirectory(primary);
        Directory.CreateDirectory(bundled);

        try
        {
            File.WriteAllBytes(Path.Combine(primary, "ggml-custom.bin"), new byte[10]);
            File.WriteAllBytes(Path.Combine(bundled, "ggml-custom.bin"), new byte[20]);
            File.WriteAllBytes(Path.Combine(bundled, "ggml-other.bin"), new byte[30]);

            var models = TranscriptionModelCatalog.Discover(primary, bundled);

            Assert.Single(models.Where(item => item.FileName == "ggml-custom.bin"));
            Assert.Contains(models, item => item.FileName == "ggml-other.bin" && item.IsInstalled);
            Assert.Equal(
                10,
                models.Single(item => item.FileName == "ggml-custom.bin").SizeBytes);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateRoot() =>
        Path.Combine(Path.GetTempPath(), "lumen-models-" + Guid.NewGuid().ToString("N"));
}
