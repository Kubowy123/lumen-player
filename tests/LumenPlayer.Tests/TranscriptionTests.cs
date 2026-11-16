using System.Text.Json;
using LumenPlayer.Core.Transcription;
using LumenPlayer.Engine.Mpv;

namespace LumenPlayer.Tests;

public sealed class TranscriptTextTests
{
    [Theory]
    [InlineData("  [Music]  ", "")]
    [InlineData("Hello   world", "Hello world")]
    [InlineData("(applause) Witaj świecie", "Witaj świecie")]
    [InlineData("♪ la la ♪", "la la")]
    [InlineData("[BLANK_AUDIO]", "")]
    public void Clean_RemovesMarkersAndNormalizesSpacing(string input, string expected)
    {
        Assert.Equal(expected, TranscriptText.Clean(input));
    }

    [Fact]
    public void TrimOverlap_RemovesRepeatedWords()
    {
        const string previous = "to jest bardzo ważne zdanie";
        const string current = "ważne zdanie i ciąg dalszy";

        var result = TranscriptText.TrimOverlap(previous, current);

        Assert.Equal("i ciąg dalszy", result);
    }

    [Fact]
    public void IsSameText_IgnoresCaseAndPunctuation()
    {
        Assert.True(TranscriptText.IsSameText("Witaj, świecie!", "witaj świecie"));
        Assert.False(TranscriptText.IsSameText("Witaj świecie", "Witaj świecie dziś"));
    }
}

public sealed class TranscriptBuilderTests
{
    [Fact]
    public void AddFinal_DropsDuplicateOverlappingSegment()
    {
        var builder = new TranscriptBuilder();
        builder.AddFinal([new TranscriptSegment(0.0, 2.0, "pierwsze zdanie")]);
        builder.AddFinal([new TranscriptSegment(0.1, 2.1, "pierwsze zdanie")]);

        var snapshot = builder.Snapshot();

        Assert.Single(snapshot.Segments);
        Assert.Equal("pierwsze zdanie", snapshot.Segments[0].Text);
    }

    [Fact]
    public void AddFinal_MergesOverlapAtWindowBoundary()
    {
        var builder = new TranscriptBuilder();
        builder.AddFinal([new TranscriptSegment(0.0, 4.0, "to jest zdanie które trwa")]);
        builder.AddFinal([new TranscriptSegment(3.5, 6.0, "które trwa dalej i dalej")]);

        var snapshot = builder.Snapshot();

        Assert.Equal(2, snapshot.Segments.Count);
        Assert.Equal("dalej i dalej", snapshot.Segments[1].Text);
        Assert.True(snapshot.Segments[1].Start >= snapshot.Segments[0].End - 0.01);
    }

    [Fact]
    public void SetPartial_IsReplacedAndClearedByFinal()
    {
        var builder = new TranscriptBuilder();
        Assert.True(builder.SetPartial(new TranscriptSegment(0.0, 1.0, "częściowy tekst")));
        Assert.NotNull(builder.Snapshot().Partial);

        builder.AddFinal([new TranscriptSegment(0.0, 1.2, "gotowy tekst")]);
        var snapshot = builder.Snapshot();

        Assert.Null(snapshot.Partial);
        Assert.Equal("gotowy tekst", snapshot.Segments[0].Text);
    }

    [Fact]
    public void SetPartial_IgnoredWhenWindowWasAlreadyFinalized()
    {
        var builder = new TranscriptBuilder();
        builder.AddFinal([new TranscriptSegment(2.5, 6.9, "rozpoznane zdanie")]);

        var changed = builder.SetPartial(new TranscriptSegment(2.5, 6.9, "rozpoznane zdanie"));

        Assert.False(changed);
        Assert.Null(builder.Snapshot().Partial);
    }

    [Fact]
    public void RemoveAfter_DiscardsStaleSegmentsAfterSeekBack()
    {
        var builder = new TranscriptBuilder();
        builder.AddFinal(
        [
            new TranscriptSegment(0.0, 2.0, "pierwsze"),
            new TranscriptSegment(2.5, 4.0, "drugie"),
            new TranscriptSegment(4.5, 6.0, "trzecie")
        ]);

        var removed = builder.RemoveAfter(2.0);

        Assert.Equal(2, removed);
        Assert.Single(builder.Snapshot().Segments);
        Assert.Equal("pierwsze", builder.Snapshot().Segments[0].Text);
    }
}

public sealed class SubtitleExporterTests
{
    private static readonly TranscriptSegment[] Segments =
    [
        new(1.5, 3.25, "Pierwszy fragment."),
        new(3.5, 5.0, "Drugi fragment.")
    ];

    [Fact]
    public void Serialize_Srt_UsesCommaMillisecondsAndNumbering()
    {
        var srt = SubtitleExporter.Serialize(Segments, SubtitleFormat.Srt);

        Assert.Contains("1\n00:00:01,500 --> 00:00:03,250\nPierwszy fragment.", srt);
        Assert.Contains("2\n00:00:03,500 --> 00:00:05,000\nDrugi fragment.", srt);
    }

    [Fact]
    public void Serialize_Vtt_StartsWithWebVtt()
    {
        var vtt = SubtitleExporter.Serialize(Segments, SubtitleFormat.Vtt);

        Assert.StartsWith("WEBVTT", vtt);
        Assert.Contains("00:00:01.500 --> 00:00:03.250", vtt);
    }

    [Fact]
    public void Serialize_Txt_ContainsTimestamps()
    {
        var txt = SubtitleExporter.Serialize(Segments, SubtitleFormat.Txt);

        Assert.Contains("[00:01] Pierwszy fragment.", txt);
        Assert.Contains("[00:03] Drugi fragment.", txt);
    }

    [Fact]
    public void Serialize_PreventsOverlappingCues()
    {
        var srt = SubtitleExporter.Serialize(
        [
            new TranscriptSegment(0.0, 4.0, "pierwszy"),
            new TranscriptSegment(1.0, 2.0, "drugi")
        ], SubtitleFormat.Srt);

        var cues = srt.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, cues.Length);
        Assert.Contains("00:00:04,001 --> 00:00:04,201", cues[1]);
    }
}

public sealed class SpeechSegmenterTests
{
    [Fact]
    public void Append_EmitsFinalWindowAfterSilence()
    {
        var segmenter = new SpeechSegmenter();
        var speech = CreateTone(0.6, amplitude: 0.3);
        var silence = new short[(int)(0.6 * SpeechSegmenter.SampleRate)];

        var first = segmenter.Append(speech);
        var second = segmenter.Append(silence);
        var windows = first.Concat(second).ToList();

        var final = Assert.Single(windows, window => window.IsFinal);
        Assert.InRange(final.Start, 0.0, 0.5);
        Assert.True(final.End > final.Start);
        Assert.True(final.End <= 1.3);
        Assert.DoesNotContain(windows, window => window.IsFinal && double.IsNaN(window.Start));
    }

    [Fact]
    public void Append_IgnoresSilenceOnly()
    {
        var segmenter = new SpeechSegmenter();
        var silence = new short[SpeechSegmenter.SampleRate * 2];

        var windows = segmenter.Append(silence);

        Assert.Empty(windows);
    }

    [Fact]
    public void Flush_ReturnsTailAndResetClearsState()
    {
        var segmenter = new SpeechSegmenter();
        segmenter.Append(CreateTone(0.8, amplitude: 0.3));

        var tail = segmenter.Flush();
        Assert.NotNull(tail);
        Assert.True(tail!.IsFinal);

        segmenter.Reset(42.0);
        var windows = segmenter.Append(new short[4]);
        Assert.Empty(windows);
    }

    private static short[] CreateTone(double seconds, double amplitude)
    {
        var count = (int)(seconds * SpeechSegmenter.SampleRate);
        var samples = new short[count];
        for (var i = 0; i < count; i++)
        {
            var value = Math.Sin(2 * Math.PI * 440 * i / SpeechSegmenter.SampleRate) * amplitude;
            samples[i] = (short)(value * short.MaxValue);
        }

        return samples;
    }
}

public sealed class MpvTrackParserTests
{
    [Fact]
    public void Parse_ReadsFfIndexIndependentlyFromMpvId()
    {
        using var document = JsonDocument.Parse(
            """
            [
              {"type":"audio","id":4,"ff-index":2,"lang":"pl","audio-channels":2},
              {"type":"sub","id":7,"ff-index":3,"title":"Polski"}
            ]
            """);

        var tracks = MpvTrackParser.Parse(document.RootElement);

        var audio = Assert.Single(tracks, track => track.Kind == Core.Models.TrackKind.Audio);
        Assert.Equal(4, audio.Id);
        Assert.Equal(2, audio.FfIndex);

        var subtitle = Assert.Single(tracks, track => track.Kind == Core.Models.TrackKind.Subtitle);
        Assert.Equal(7, subtitle.Id);
        Assert.Equal(3, subtitle.FfIndex);
    }

    [Fact]
    public void Parse_MissingFfIndex_LeavesNull()
    {
        using var document = JsonDocument.Parse("""[{"type":"audio","id":1}]""");

        var track = Assert.Single(MpvTrackParser.Parse(document.RootElement));

        Assert.Null(track.FfIndex);
    }
}
