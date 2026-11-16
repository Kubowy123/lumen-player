namespace LumenPlayer.Core.Transcription;

/// <summary>Okno audio przekazywane do rozpoznawania mowy.</summary>
public sealed class AudioWindow
{
    public required short[] Samples { get; init; }
    public required double Start { get; init; }
    public required double End { get; init; }
    public required bool IsFinal { get; init; }
    public long Sequence { get; init; }

    public double Duration => End - Start;
}

public sealed class SpeechSegmenterOptions
{
    /// <summary>Ile sekund dźwięku przed początkiem wypowiedzi dołączyć (kontekst).</summary>
    public double PrerollSeconds { get; init; } = 0.35;

    /// <summary>Po ilu sekundach ciszy uznać wypowiedź za zakończoną.</summary>
    public double SilenceSeconds { get; init; } = 0.45;

    /// <summary>Minimalna długość wypowiedzi, aby ją transkrybować.</summary>
    public double MinimumSpeechSeconds { get; init; } = 0.30;

    /// <summary>Maksymalna długość pojedynczego okna (dłuższe wypowiedzi są dzielone).</summary>
    public double MaxWindowSeconds { get; init; } = 10.0;

    /// <summary>Zakładka przy dzieleniu zbyt długiej wypowiedzi.</summary>
    public double OverlapSeconds { get; init; } = 0.40;

    /// <summary>Dolny próg RMS uznania ramki za mowę (0-1).</summary>
    public double SpeechThreshold { get; init; } = 0.006;

    public bool EmitPartialResults { get; init; } = true;

    /// <summary>Co ile sekund mowy odświeżać wynik częściowy.</summary>
    public double PartialIntervalSeconds { get; init; } = 3.0;

    /// <summary>Minimalna długość wypowiedzi, zanim pojawi się wynik częściowy.</summary>
    public double PartialMinimumSeconds { get; init; } = 1.2;
}

/// <summary>
/// Detekcja aktywności głosu (VAD) oparta na energii ramek oraz dzielenie
/// strumienia na okna z zakładką. Nie wymaga dodatkowego modelu.
/// </summary>
public sealed class SpeechSegmenter
{
    public const int SampleRate = 16000;
    public const int FrameSamples = 320; // 20 ms
    private const double FrameSeconds = (double)FrameSamples / SampleRate;

    private readonly SpeechSegmenterOptions _options;
    private readonly int _maxPrerollFrames;
    private readonly List<short> _frameBuffer = new(FrameSamples);
    private readonly List<short> _segment = new(SampleRate * 12);
    private readonly Queue<(double Time, short[] Samples)> _preroll = new();

    private double _clock;
    private double _segmentStart;
    private bool _inSpeech;
    private int _speechRun;
    private int _speechFrames;
    private int _silenceFrames;
    private int _lastSpeechSample;
    private int _lastPartialSample;
    private double _noiseFloor = 0.004;
    private long _sequence;

    public SpeechSegmenter(SpeechSegmenterOptions? options = null)
    {
        _options = options ?? new SpeechSegmenterOptions();
        _maxPrerollFrames = Math.Max(1, (int)Math.Ceiling(_options.PrerollSeconds / FrameSeconds));
    }

    /// <summary>Resetuje stan i ustawia pozycję początkową strumienia (sekundy materiału).</summary>
    public void Reset(double position)
    {
        _frameBuffer.Clear();
        _segment.Clear();
        _preroll.Clear();
        _clock = Math.Max(0, position);
        _segmentStart = _clock;
        _inSpeech = false;
        _speechRun = 0;
        _speechFrames = 0;
        _silenceFrames = 0;
        _lastSpeechSample = 0;
        _lastPartialSample = 0;
        _noiseFloor = 0.004;
    }

    public IReadOnlyList<AudioWindow> Append(ReadOnlySpan<short> samples)
    {
        var windows = new List<AudioWindow>(1);
        var offset = 0;
        while (offset < samples.Length)
        {
            var take = Math.Min(FrameSamples - _frameBuffer.Count, samples.Length - offset);
            for (var i = 0; i < take; i++)
            {
                _frameBuffer.Add(samples[offset + i]);
            }

            offset += take;
            if (_frameBuffer.Count == FrameSamples)
            {
                ProcessFrame(windows);
            }
        }

        return windows;
    }

    /// <summary>Kończy bieżącą wypowiedź (pauza, koniec materiału, przewinięcie).</summary>
    public AudioWindow? Flush()
    {
        _frameBuffer.Clear();
        if (!_inSpeech) return null;

        var window = FinalizeCurrent(trimTrailingSilence: true);
        ResetSpeechState();
        return window;
    }

    private void ProcessFrame(List<AudioWindow> windows)
    {
        var frame = _frameBuffer.ToArray();
        _frameBuffer.Clear();

        var time = _clock;
        _clock += FrameSeconds;

        double sum = 0;
        foreach (var sample in frame)
        {
            var value = sample / 32768.0;
            sum += value * value;
        }

        var rms = Math.Sqrt(sum / frame.Length);
        var threshold = Math.Clamp(_noiseFloor * 3.2, _options.SpeechThreshold, 0.08);
        var isSpeech = rms >= threshold;

        if (!_inSpeech)
        {
            _preroll.Enqueue((time, frame));
            while (_preroll.Count > _maxPrerollFrames)
            {
                _preroll.Dequeue();
            }

            if (isSpeech)
            {
                _speechRun++;
            }
            else
            {
                _speechRun = 0;
                _noiseFloor = (_noiseFloor * 0.97) + (rms * 0.03);
            }

            if (_speechRun < 2) return;

            // Dwie kolejne ramki mowy — zaczynamy wypowiedź wraz z prerollem.
            _segment.Clear();
            var first = true;
            foreach (var (prerollTime, prerollFrame) in _preroll)
            {
                if (first)
                {
                    _segmentStart = prerollTime;
                    first = false;
                }

                _segment.AddRange(prerollFrame);
            }

            _preroll.Clear();
            _inSpeech = true;
            _speechFrames = _speechRun;
            _silenceFrames = 0;
            _lastSpeechSample = _segment.Count;
            _lastPartialSample = 0;
            return;
        }

        _segment.AddRange(frame);
        if (isSpeech)
        {
            _speechFrames++;
            _silenceFrames = 0;
            _lastSpeechSample = _segment.Count;
            _noiseFloor = Math.Min(_noiseFloor + (rms * 0.01), 0.02);
        }
        else
        {
            _silenceFrames++;
        }

        var duration = _segment.Count / (double)SampleRate;

        if (_silenceFrames * FrameSeconds >= _options.SilenceSeconds)
        {
            var finished = FinalizeCurrent(trimTrailingSilence: true);
            if (finished is not null) windows.Add(finished);
            ResetSpeechState();
            return;
        }

        if (duration >= _options.MaxWindowSeconds)
        {
            var finished = FinalizeCurrent(trimTrailingSilence: false);
            if (finished is not null) windows.Add(finished);
            StartOverlapContinuation();
            return;
        }

        if (_options.EmitPartialResults &&
            duration >= _options.PartialMinimumSeconds &&
            _segment.Count - _lastPartialSample >= _options.PartialIntervalSeconds * SampleRate)
        {
            _lastPartialSample = _segment.Count;
            var partial = CreateWindow(trimTrailingSilence: true, isFinal: false);
            if (partial is not null) windows.Add(partial);
        }
    }

    private AudioWindow? FinalizeCurrent(bool trimTrailingSilence)
    {
        if (_speechFrames * FrameSeconds < _options.MinimumSpeechSeconds)
        {
            return null;
        }

        return CreateWindow(trimTrailingSilence, isFinal: true);
    }

    private AudioWindow? CreateWindow(bool trimTrailingSilence, bool isFinal)
    {
        var length = _segment.Count;
        if (trimTrailingSilence)
        {
            var padding = (int)(0.20 * SampleRate);
            length = Math.Min(length, _lastSpeechSample + padding);
        }

        if (length < SampleRate / 5)
        {
            return null;
        }

        var samples = new short[length];
        _segment.CopyTo(0, samples, 0, length);
        var start = _segmentStart;
        var end = start + (length / (double)SampleRate);
        return new AudioWindow
        {
            Samples = samples,
            Start = start,
            End = end,
            IsFinal = isFinal,
            Sequence = _sequence++
        };
    }

    private void StartOverlapContinuation()
    {
        var overlap = Math.Min((int)(_options.OverlapSeconds * SampleRate), _segment.Count);
        var tail = new short[overlap];
        if (overlap > 0)
        {
            _segment.CopyTo(_segment.Count - overlap, tail, 0, overlap);
        }

        var start = _segmentStart + ((_segment.Count - overlap) / (double)SampleRate);
        _segment.Clear();
        _segment.AddRange(tail);
        _segmentStart = start;
        _speechFrames = Math.Max(1, overlap / FrameSamples);
        _silenceFrames = 0;
        _lastSpeechSample = _segment.Count;
        _lastPartialSample = 0;
        _inSpeech = true;
    }

    private void ResetSpeechState()
    {
        _segment.Clear();
        _preroll.Clear();
        _inSpeech = false;
        _speechRun = 0;
        _speechFrames = 0;
        _silenceFrames = 0;
        _lastSpeechSample = 0;
        _lastPartialSample = 0;
    }
}
