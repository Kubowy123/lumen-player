using System.Text;
using System.Text.RegularExpressions;

namespace LumenPlayer.Core.Transcription;

/// <summary>
/// Porządkowanie tekstu z whisper.cpp: usuwanie artefaktów, sklejanie okien
/// i eliminowanie powtórzeń na granicach fragmentów.
/// </summary>
public static partial class TranscriptText
{
    private static readonly HashSet<string> NonSpeechMarkers = new(StringComparer.OrdinalIgnoreCase)
    {
        "music", "muzyka", "applause", "oklaski", "laughter", "śmiech", "laughs", "laughing",
        "blank_audio", "blank audio", "silence", "cisza", "inaudible", "nieczytelne",
        "sound", "dźwięk", "noise", "szum", "cheering", "wiwaty", "sigh", "sighs", "wzdycha",
        "beep", "beeping", "static", "instrumental", "soft music", "background music"
    };

    private static readonly char[] WordTrimChars = [',', '.', '!', '?', ';', ':', '„', '”', '"', '\'', '…', '–', '—', '-', '(', ')', '[', ']'];

    /// <summary>Czyści pojedynczy fragment tekstu. Zwraca pusty łańcuch, jeśli nic nie zostało.</summary>
    public static string Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;

        var value = text
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Replace('\u00A0', ' ')
            .Replace('♪', ' ')
            .Replace('♫', ' ');

        value = BracketedMarker().Replace(value, match =>
        {
            var inner = match.Value.Trim('[', ']', '(', ')', '*', ' ');
            return inner.Length == 0 || NonSpeechMarkers.Contains(inner) ? " " : match.Value;
        });

        value = Whitespace().Replace(value, " ").Trim();
        value = value.Trim(' ', '-', '–', '—', '…');
        value = FixSpacingBeforePunctuation().Replace(value, "$1");
        return HasContent(value) ? value : string.Empty;
    }

    /// <summary>Czy tekst zawiera cokolwiek poza interpunkcją i symbolami.</summary>
    public static bool HasContent(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (var c in text)
        {
            if (char.IsLetterOrDigit(c)) return true;
        }

        return false;
    }

    /// <summary>
    /// Usuwa z początku <paramref name="current"/> wyrazy powtarzające koniec
    /// <paramref name="previous"/> (typowe przy nakładających się oknach analizy).
    /// </summary>
    public static string TrimOverlap(string? previous, string current, int maxWords = 10)
    {
        if (string.IsNullOrWhiteSpace(previous) || string.IsNullOrWhiteSpace(current)) return current;

        var previousWords = SplitWords(previous);
        var currentWords = SplitWords(current);
        var limit = Math.Min(maxWords, Math.Min(previousWords.Length, currentWords.Length));
        for (var count = limit; count >= 2; count--)
        {
            var matches = true;
            for (var i = 0; i < count; i++)
            {
                if (!WordEquals(previousWords[previousWords.Length - count + i], currentWords[i]))
                {
                    matches = false;
                    break;
                }
            }

            if (!matches) continue;

            var remainder = currentWords.Length == count
                ? string.Empty
                : string.Join(' ', currentWords.AsSpan(count));
            return remainder;
        }

        return current;
    }

    /// <summary>Czy dwa fragmenty są tym samym tekstem (ignorując interpunkcję i wielkość liter).</summary>
    public static bool IsSameText(string? first, string? second)
    {
        if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(second)) return false;
        var a = SplitWords(first);
        var b = SplitWords(second);
        if (a.Length != b.Length) return false;
        for (var i = 0; i < a.Length; i++)
        {
            if (!WordEquals(a[i], b[i])) return false;
        }

        return true;
    }

    private static string[] SplitWords(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static bool WordEquals(string a, string b) =>
        string.Equals(a.Trim(WordTrimChars), b.Trim(WordTrimChars), StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"\[[^\[\]]{0,80}\]|\([^()]{0,80}\)|\*[^*]{0,80}\*", RegexOptions.CultureInvariant)]
    private static partial Regex BracketedMarker();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"\s+([,.;:!?])", RegexOptions.CultureInvariant)]
    private static partial Regex FixSpacingBeforePunctuation();
}
