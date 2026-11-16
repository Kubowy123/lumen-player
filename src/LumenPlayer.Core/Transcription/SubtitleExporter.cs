using System.Globalization;
using System.Text;

namespace LumenPlayer.Core.Transcription;

public enum SubtitleFormat
{
    Srt,
    Vtt,
    Txt
}

/// <summary>Zapis transkrypcji do SRT, VTT i TXT.</summary>
public static class SubtitleExporter
{
    public static string Serialize(IEnumerable<TranscriptSegment> segments, SubtitleFormat format)
    {
        var list = Normalize(segments);
        return format switch
        {
            SubtitleFormat.Vtt => ToVtt(list),
            SubtitleFormat.Txt => ToTxt(list),
            _ => ToSrt(list)
        };
    }

    public static void Save(string path, IEnumerable<TranscriptSegment> segments, SubtitleFormat format)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, Serialize(segments, format), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    public static string DefaultExtension(SubtitleFormat format) => format switch
    {
        SubtitleFormat.Vtt => ".vtt",
        SubtitleFormat.Txt => ".txt",
        _ => ".srt"
    };

    private static List<TranscriptSegment> Normalize(IEnumerable<TranscriptSegment> segments)
    {
        var list = new List<TranscriptSegment>();
        foreach (var segment in segments)
        {
            var text = TranscriptText.Clean(segment.Text);
            if (text.Length == 0) continue;

            var start = Math.Max(0, segment.Start);
            var end = Math.Max(start + 0.2, segment.End);

            if (list.Count > 0)
            {
                var previous = list[^1];
                if (start < previous.End)
                {
                    start = previous.End + 0.001;
                }

                if (end <= start)
                {
                    end = start + 0.2;
                }

                if (TranscriptText.IsSameText(previous.Text, text) && start - previous.Start < 0.5)
                {
                    continue;
                }
            }

            list.Add(new TranscriptSegment(start, end, text));
        }

        list.Sort(static (a, b) => a.Start.CompareTo(b.Start));
        return list;
    }

    private static string ToSrt(IReadOnlyList<TranscriptSegment> segments)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < segments.Count; i++)
        {
            var segment = segments[i];
            builder.Append(i + 1).Append('\n');
            builder.Append(FormatSrt(segment.Start)).Append(" --> ").Append(FormatSrt(segment.End)).Append('\n');
            builder.Append(segment.Text).Append('\n');
            builder.Append('\n');
        }

        return builder.ToString();
    }

    private static string ToVtt(IReadOnlyList<TranscriptSegment> segments)
    {
        var builder = new StringBuilder("WEBVTT\n\n");
        for (var i = 0; i < segments.Count; i++)
        {
            var segment = segments[i];
            builder.Append(i + 1).Append('\n');
            builder.Append(FormatVtt(segment.Start)).Append(" --> ").Append(FormatVtt(segment.End)).Append('\n');
            builder.Append(segment.Text).Append('\n');
            builder.Append('\n');
        }

        return builder.ToString();
    }

    private static string ToTxt(IReadOnlyList<TranscriptSegment> segments)
    {
        var builder = new StringBuilder();
        foreach (var segment in segments)
        {
            builder.Append('[').Append(FormatClock(segment.Start)).Append("] ").Append(segment.Text).Append('\n');
        }

        return builder.ToString();
    }

    private static string FormatSrt(double seconds)
    {
        var (hours, minutes, secs, millis) = Split(seconds);
        return FormattableString.Invariant($"{hours:00}:{minutes:00}:{secs:00},{millis:000}");
    }

    private static string FormatVtt(double seconds)
    {
        var (hours, minutes, secs, millis) = Split(seconds);
        return FormattableString.Invariant($"{hours:00}:{minutes:00}:{secs:00}.{millis:000}");
    }

    private static string FormatClock(double seconds)
    {
        var (hours, minutes, secs, _) = Split(seconds);
        return hours > 0
            ? FormattableString.Invariant($"{hours:00}:{minutes:00}:{secs:00}")
            : FormattableString.Invariant($"{minutes:00}:{secs:00}");
    }

    private static (int Hours, int Minutes, int Seconds, int Millis) Split(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < 0) value = 0;
        var totalMillis = (long)Math.Round(value * 1000.0, MidpointRounding.AwayFromZero);
        var millis = (int)(totalMillis % 1000);
        var totalSeconds = totalMillis / 1000;
        var seconds = (int)(totalSeconds % 60);
        var totalMinutes = totalSeconds / 60;
        var minutes = (int)(totalMinutes % 60);
        var hours = (int)Math.Min(totalMinutes / 60, 999);
        return (hours, minutes, seconds, millis);
    }

    public static string FormatInvariant(double seconds) =>
        seconds.ToString("0.###", CultureInfo.InvariantCulture);
}
