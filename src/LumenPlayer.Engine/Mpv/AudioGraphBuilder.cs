using System.Globalization;
using LumenPlayer.Core.Models;

namespace LumenPlayer.Engine.Mpv;

public readonly record struct AudioMixTrack(int TrackId, double Volume);

public static class MpvAudioGraphBuilder
{
    /// <summary>
    /// Maksymalny poziom wyjścia grafu przed końcowym wzmocnieniem głośności mpv.
    /// Zapewnia zapas, dzięki któremu maksymalna głośność (130%) nie powoduje twardego clippingu.
    /// </summary>
    public const double OutputCeiling = 0.95;

    /// <summary>
    /// mpv skaluje głośność sześciennie względem 100%. Dla głośności powyżej 100%
    /// limitator musi mieć odpowiednio niższy sufit, aby po wzmocnieniu mpv nie było clippingu.
    /// </summary>
    public static double GetLimiterCeiling(double volumePercent)
    {
        var normalized = Math.Clamp(volumePercent, 0, 130) / 100.0;
        var gain = normalized * normalized * normalized;
        return gain > 1.0 ? OutputCeiling / gain : OutputCeiling;
    }

    /// <summary>
    /// Buduje jeden kompletny graf lavfi-complex: miks ścieżek, korekcję EQ i limitator.
    /// Dzięki temu EQ i miks nie są rozdzielone między af i lavfi-complex (mpv potrafił
    /// ignorować af w trakcie odtwarzania, a po ponownym wczytaniu pliku nakładać oba filtry).
    /// Zwraca null, jeśli wystarczy zwykłe odtwarzanie pojedynczej ścieżki bez przetwarzania.
    /// </summary>
    public static string? Build(
        IEnumerable<AudioMixTrack> tracks,
        double eqPreampDb = 0,
        IReadOnlyList<double>? eqGains = null,
        IReadOnlyList<double>? eqFrequencies = null,
        double volumePercent = 100)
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

        var eqFilters = EqFilterBuilder.BuildFilters(
            eqPreampDb,
            eqGains ?? Array.Empty<double>(),
            eqFrequencies ?? Array.Empty<double>());
        var singleUnity = list.Count == 1 && Math.Abs(list[0].Volume - 1.0) < 0.0005;
        var limiterNeeded = GetLimiterCeiling(volumePercent) < OutputCeiling - 1e-9;
        if (singleUnity && eqFilters.Count == 0 && !limiterNeeded)
        {
            return null;
        }

        var limiter = $"alimiter=level=false:limit={Format(GetLimiterCeiling(volumePercent))}:latency=1";

        if (list.Count == 1)
        {
            var filters = new List<string>();
            if (!singleUnity)
            {
                filters.Add($"volume={Format(list[0].Volume)}");
            }

            filters.AddRange(eqFilters);
            filters.Add(limiter);
            return $"[aid{list[0].TrackId}]{string.Join(",", filters)}[ao]";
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
        var chain = new List<string>(eqFilters.Count + 2)
        {
            $"amix=inputs={list.Count}:normalize=0:dropout_transition=0"
        };
        chain.AddRange(eqFilters);
        chain.Add(limiter);
        parts.Add($"{labels}{string.Join(",", chain)}[ao]");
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

    public static IReadOnlyList<string> BuildFilters(
        double preampDb,
        IReadOnlyList<double> gains,
        IReadOnlyList<double> frequencies)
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

        return filters;
    }

    public static string? Build(double preampDb, IReadOnlyList<double> gains, IReadOnlyList<double> frequencies)
    {
        var filters = BuildFilters(preampDb, gains, frequencies);
        if (filters.Count == 0)
        {
            return null;
        }

        return "lavfi=[" + string.Join(",", filters) + "]";
    }
}
