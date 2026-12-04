using System.Text.Json;
using System.Text.Json.Serialization;
using LumenPlayer.Core.Models;

namespace LumenPlayer.Tests;

public sealed class AppearanceSettingsTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Converters = { new JsonStringEnumConverter() }
    };
    [Fact]
    public void AppearanceDefaults_AreSane()
    {
        var settings = new AppSettings();

        Assert.Equal("default", settings.AppearanceTheme);
        Assert.Equal("#FFB454", settings.AccentColor);
        Assert.InRange(settings.AccentSoftPercent, 5, 60);
        Assert.InRange(settings.UiCornerRadius, 0, 18);
        Assert.True(settings.ShowAbMarkers);
        Assert.True(settings.HighlightAbLoopRegion);
    }

    [Fact]
    public void AppearanceSettings_JsonRoundTrip()
    {
        var settings = new AppSettings
        {
            AppearanceTheme = "oled",
            AccentColor = "#4FD8E8",
            AccentSoftPercent = 24,
            UiCornerRadius = 12,
            ShowAbMarkers = false,
            HighlightAbLoopRegion = false
        };

        var json = JsonSerializer.Serialize(settings, Options);
        var copy = JsonSerializer.Deserialize<AppSettings>(json, Options);

        Assert.NotNull(copy);
        Assert.Equal("oled", copy!.AppearanceTheme);
        Assert.Equal("#4FD8E8", copy.AccentColor);
        Assert.Equal(24, copy.AccentSoftPercent);
        Assert.Equal(12, copy.UiCornerRadius);
        Assert.False(copy.ShowAbMarkers);
        Assert.False(copy.HighlightAbLoopRegion);
    }

    [Fact]
    public void LegacySettings_ReceiveAppearanceDefaults()
    {
        const string legacy = "{\"SchemaVersion\":2,\"Volume\":80}";

        var settings = JsonSerializer.Deserialize<AppSettings>(legacy, Options);

        Assert.NotNull(settings);
        Assert.Equal("default", settings!.AppearanceTheme);
        Assert.Equal("#FFB454", settings.AccentColor);
        Assert.InRange(settings.AccentSoftPercent, 5, 60);
        Assert.True(settings.ShowAbMarkers);
    }
}
