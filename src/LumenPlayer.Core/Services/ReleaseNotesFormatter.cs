namespace LumenPlayer.Core.Services;

/// <summary>
/// Zamienia prosty Markdown z opisu wydania GitHub na czytelny tekst
/// wyświetlany w Ustawieniach.
/// </summary>
public static class ReleaseNotesFormatter
{
    public static string ToPlainText(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
        {
            return string.Empty;
        }

        var lines = notes
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');

        var result = new List<string>(lines.Length);
        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();
            var trimmed = line.TrimStart();

            if (trimmed.StartsWith('#'))
            {
                line = trimmed.TrimStart('#').Trim();
                if (line.Length == 0)
                {
                    continue;
                }
            }
            else if (trimmed.StartsWith("- ", StringComparison.Ordinal) ||
                     trimmed.StartsWith("* ", StringComparison.Ordinal))
            {
                line = "• " + trimmed[2..].TrimStart();
            }

            line = line
                .Replace("**", string.Empty, StringComparison.Ordinal)
                .Replace("__", string.Empty, StringComparison.Ordinal)
                .Replace("`", string.Empty, StringComparison.Ordinal);

            result.Add(line);
        }

        var text = string.Join('\n', result);
        while (text.Contains("\n\n\n", StringComparison.Ordinal))
        {
            text = text.Replace("\n\n\n", "\n\n", StringComparison.Ordinal);
        }

        return text.Trim();
    }
}
