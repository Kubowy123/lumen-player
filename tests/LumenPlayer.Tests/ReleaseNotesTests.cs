using LumenPlayer.Core.Services;

namespace LumenPlayer.Tests;

public sealed class ReleaseNotesTests
{
    [Fact]
    public void EmptyNotesReturnEmptyText()
    {
        Assert.Equal(string.Empty, ReleaseNotesFormatter.ToPlainText(null));
        Assert.Equal(string.Empty, ReleaseNotesFormatter.ToPlainText("   "));
    }

    [Fact]
    public void HeadingsAndBoldMarkersAreRemoved()
    {
        var text = ReleaseNotesFormatter.ToPlainText(
            "# Lumen Player 26.3.1\n\n## Najważniejsze zmiany\n\n- **Szybsze aktualizacje**");

        Assert.Equal(
            "Lumen Player 26.3.1\n\nNajważniejsze zmiany\n\n• Szybsze aktualizacje",
            text);
    }

    [Fact]
    public void ListsUseBulletsAndInlineCodeIsRemoved()
    {
        var text = ReleaseNotesFormatter.ToPlainText(
            "- Instalator: `LumenPlayer-26.3.1-Setup.exe`\n* Druga pozycja");

        Assert.Equal(
            "• Instalator: LumenPlayer-26.3.1-Setup.exe\n• Druga pozycja",
            text);
    }

    [Fact]
    public void RepeatedBlankLinesAreCollapsed()
    {
        var text = ReleaseNotesFormatter.ToPlainText("Pierwszy\n\n\n\nDrugi\r\n\r\n\r\nTrzeci");

        Assert.Equal("Pierwszy\n\nDrugi\n\nTrzeci", text);
    }
}
