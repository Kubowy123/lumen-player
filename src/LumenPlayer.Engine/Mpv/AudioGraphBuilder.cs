using System.Globalization;
using LumenPlayer.Core.Models;

namespace LumenPlayer.Engine.Mpv;

public readonly record struct AudioMixTrack(int TrackId, double Volume);

public static class MpvAudioGraphBuilder
{
    /// <summary>
    /// Buduje graf lavfi-complex, który miksuje wszystkie włączone ścieżki audio.
    /// Zwraca null, jeśli wystarczy zwykłe wybranie pojedynczej ścieżki (aid).
    /// </summary>
    public static string? Build(IEnumerable<AudioMixTrack> tracks)
    {
        var list = tracks
            .Where(t => t.TrackId > 0)
            .GroupBy(t => t.TrackId)
            .Select(g => new AudioMixTrack(g.Key, Math.Clamp(g.Last().Volume, 0, 2)))
            .OrderBy(t => t.TrackId)
            .ToList();

        if (list.Count == 0)
        {
            return null;
        }

        if (list.Count == 1 && Math.Abs(list[0].Volume - 1.0) < 0.0005)
        {
            return null;
        }

        if (list.Count == 1)
        {
            return $"[aid{list[0].TrackId}]volume={Format(list[0].Volume)}[ao]";
        }

        var parts = new List<string>(list.Count + 1);
        for (var i = 0; i < list.Count; i++)
        {
            if (Math.Abs(list[i].Volume - 1.0) < 0.0005)
            {
                parts.Add($"[aid{list[i].TrackId}]anull[a{i}]");
            }
            else
            {
                parts.Add($"[aid{list[i].TrackId}]volume={Format(list[i].Volume)}[a{i}]");
            }
        }

        var labels = string.Concat(Enumerable.Range(0, list.Count).Select(i => $"[a{i}]"));
        parts.Add($"{labels}amix=inputs={list.Count}:normalize=0:dropout_transition=0,alimiter=level=false:limit=0.98[ao]");
        return string.Join(";", parts);
    }

    public static string GetSingleTrackAid(IEnumerable<AudioMixTrack> tracks, int? fallbackTrackId)
    {
        var list = tracks.Where(t => t.TrackId > 0).Select(t => t.TrackId).Distinct().ToList();
        return list.Count > 0 ? list[0].ToString(CultureInfo.InvariantCulture) : fallbackTrackId?.ToString(CultureInfo.InvariantCulture) ?? "no";
    }

    private static string Format(double value)
        => value.ToString("0.####", CultureInfo.InvariantCulture);
}

public static class EqFilterBuilder
{
    public const int BandCount = EqPresetLibrary.BandCount;

    public static string? Build(double preampDb, IReadOnlyList<double> gains, IReadOnlyList<double> frequencies)
    {
        var filters = new List<string>();
        var preamp = Math.Clamp(preampDb, -24, 24);
        if (Math.Abs(preamp) > 0.01)
        {
            filters.Add($"volume={preamp.ToString("0.##", CultureInfo.InvariantCulture)}dB");
        }

        for (var i = 0; i < BandCount; i++)
        {
            var gain = i < gains.Count ? Math.Clamp(gains[i], -24, 24) : 0;
            if (Math.Abs(gain) < 0.01)
            {
                continue;
            }

            var frequency = i < frequencies.Count ? frequencies[i] : EqPresetLibrary.DefaultFrequencies[i];
            frequency = Math.Clamp(frequency, 20, 20000);
            filters.Add(
                $"equalizer=f={frequency.ToString("0.###", CultureInfo.InvariantCulture)}:t=q:w=1.2:g={gain.ToString("0.##", CultureInfo.InvariantCulture)}");
        }

        if (filters.Count == 0)
        {
            return null;
        }

        return "lavfi=[" + string.Join(",", filters) + "]";
    }
}
