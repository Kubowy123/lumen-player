namespace LumenPlayer.Core.Transcription;

/// <summary>
/// Gromadzi zatwierdzone fragmenty transkrypcji w czasie materiału, eliminuje
/// powtórzenia na granicach okien i udostępnia spójny obraz dla napisów.
/// Klasa jest bezpieczna wątkowo.
/// </summary>
public sealed class TranscriptBuilder
{
    private readonly object _sync = new();
    private readonly List<TranscriptSegment> _segments = [];
    private TranscriptSegment? _partial;

    public int FinalCount
    {
        get
        {
            lock (_sync) return _segments.Count;
        }
    }

    public double LastFinalEnd
    {
        get
        {
            lock (_sync) return _segments.Count > 0 ? _segments[^1].End : 0;
        }
    }

    public TranscriptSnapshot Snapshot()
    {
        lock (_sync)
        {
            return new TranscriptSnapshot(_segments.ToArray(), _partial);
        }
    }

    /// <summary>Dodaje zatwierdzone fragmenty. Zwraca true, jeśli obraz się zmienił.</summary>
    public bool AddFinal(IReadOnlyList<TranscriptSegment> segments)
    {
        if (segments.Count == 0) return false;

        lock (_sync)
        {
            var changed = false;
            foreach (var raw in segments)
            {
                var text = TranscriptText.Clean(raw.Text);
                if (text.Length == 0) continue;

                var start = Math.Max(0, raw.Start);
                var end = Math.Max(start + 0.05, raw.End);

                if (_segments.Count > 0)
                {
                    var previous = _segments[^1];
                    var overlapsPrevious = start < previous.End + 0.75;
                    if (overlapsPrevious)
                    {
                        if (TranscriptText.IsSameText(previous.Text, text) && start <= previous.End + 0.2)
                        {
                            continue;
                        }

                        text = TranscriptText.TrimOverlap(previous.Text, text);
                        if (text.Length == 0) continue;

                        // Ten sam przedział czasu co poprzedni fragment — to duplikat.
                        if (start <= previous.Start + 0.2 && end <= previous.End + 0.2) continue;

                        if (start < previous.Start) start = previous.Start;
                        if (start < previous.End - 0.02) start = previous.End - 0.02;
                    }
                }

                if (end <= start + 0.02) end = start + 0.5;

                _segments.Add(new TranscriptSegment(start, end, text));
                changed = true;
            }

            if (changed)
            {
                NormalizeTimeline();
            }

            // Wynik częściowy przykryty zatwierdzonym tekstem nie jest już potrzebny.
            if (_partial is { } partial && _segments.Count > 0 && partial.Start <= _segments[^1].End + 0.3)
            {
                _partial = null;
            }

            return changed;
        }
    }

    /// <summary>Ustawia lub czyści tymczasowy wynik częściowy.</summary>
    public bool SetPartial(TranscriptSegment? partial)
    {
        if (partial is { } value)
        {
            var text = TranscriptText.Clean(value.Text);
            if (text.Length == 0)
            {
                return ClearPartial();
            }

            var start = Math.Max(0, value.Start);
            var end = Math.Max(start + 0.4, value.End);

            lock (_sync)
            {
                if (_segments.Count > 0)
                {
                    var previous = _segments[^1];
                    // Wynik częściowy dotyczy fragmentu, który już został zatwierdzony —
                    // spóźniony partial nie może wracać na ekran jako duplikat.
                    if (start < previous.End - 0.25)
                    {
                        return ClearPartial();
                    }

                    if (start < previous.End + 0.75)
                    {
                        text = TranscriptText.TrimOverlap(previous.Text, text);
                        if (text.Length == 0) return ClearPartial();
                        if (start < previous.End) start = previous.End;
                    }
                }

                if (_partial is { } existing &&
                    Math.Abs(existing.Start - start) < 0.01 &&
                    Math.Abs(existing.End - end) < 0.01 &&
                    string.Equals(existing.Text, text, StringComparison.Ordinal))
                {
                    return false;
                }

                _partial = new TranscriptSegment(start, end, text);
                return true;
            }
        }

        return ClearPartial();
    }

    public bool ClearPartial()
    {
        lock (_sync)
        {
            if (_partial is null) return false;
            _partial = null;
            return true;
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _segments.Clear();
            _partial = null;
        }
    }

    /// <summary>Usuwa fragmenty, które zaczynają się po podanym czasie (np. po przewinięciu wstecz).</summary>
    public int RemoveAfter(double time)
    {
        lock (_sync)
        {
            var removed = _segments.RemoveAll(segment => segment.Start >= time - 0.001);
            if (removed > 0)
            {
                NormalizeTimeline();
            }

            // Fragment rozpoczęty przed nową pozycją nie może sięgać w przyszłość.
            for (var i = 0; i < _segments.Count; i++)
            {
                var segment = _segments[i];
                if (segment.End > time + 0.02)
                {
                    _segments[i] = segment with { End = Math.Max(segment.Start + 0.05, time) };
                }
            }

            return removed;
        }
    }

    private void NormalizeTimeline()
    {
        _segments.Sort(static (a, b) => a.Start.CompareTo(b.Start));
        for (var i = 1; i < _segments.Count; i++)
        {
            var previous = _segments[i - 1];
            var current = _segments[i];
            if (current.Start >= previous.End) continue;

            var start = previous.End;
            var end = Math.Max(start + 0.05, current.End);
            _segments[i] = current with { Start = start, End = end };
        }
    }
}
