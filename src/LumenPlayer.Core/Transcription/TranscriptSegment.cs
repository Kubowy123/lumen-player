namespace LumenPlayer.Core.Transcription;

/// <summary>Pojedynczy, zatwierdzony fragment transkrypcji w czasie materiału (sekundy).</summary>
public readonly record struct TranscriptSegment(double Start, double End, string Text)
{
    public double Duration => Math.Max(0, End - Start);
}

/// <summary>
/// Niemutowalny obraz transkrypcji: zatwierdzone fragmenty oraz opcjonalny
/// wynik częściowy (tymczasowy), który nie został jeszcze potwierdzony.
/// </summary>
public sealed class TranscriptSnapshot
{
    public static TranscriptSnapshot Empty { get; } = new([], null);

    public TranscriptSnapshot(IReadOnlyList<TranscriptSegment> segments, TranscriptSegment? partial)
    {
        Segments = segments;
        Partial = partial;
    }

    public IReadOnlyList<TranscriptSegment> Segments { get; }
    public TranscriptSegment? Partial { get; }
    public bool IsEmpty => Segments.Count == 0 && Partial is null;
    public int FinalCount => Segments.Count;

    public double End
    {
        get
        {
            var end = Segments.Count > 0 ? Segments[^1].End : 0;
            if (Partial is { } partial && partial.End > end) end = partial.End;
            return end;
        }
    }

    /// <summary>Fragmenty do wyświetlenia: zatwierdzone + ewentualny wynik częściowy.</summary>
    public IReadOnlyList<TranscriptSegment> ToDisplaySegments()
    {
        if (Partial is not { } partial)
        {
            return Segments;
        }

        var list = new List<TranscriptSegment>(Segments.Count + 1);
        list.AddRange(Segments);
        list.Add(partial);
        return list;
    }
}
