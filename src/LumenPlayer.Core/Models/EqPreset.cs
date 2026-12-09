using LumenPlayer.Core.Localization;

namespace LumenPlayer.Core.Models;

public sealed class EqPreset
{
    public string Name { get; set; } = "Własny";
    public double PreampDb { get; set; }
    public double[] Gains { get; set; } = EqPresetLibrary.CreateFlatGains();
    public double[] Frequencies { get; set; } = EqPresetLibrary.DefaultFrequencies.ToArray();
    public bool IsBuiltIn { get; set; }

    public string DisplayName => LocalizationService.Instance.T(Name);

    public override string ToString() => DisplayName;

    public EqPreset Clone() => new()
    {
        Name = Name,
        PreampDb = PreampDb,
        Gains = (double[])Gains.Clone(),
        Frequencies = (double[])Frequencies.Clone(),
        IsBuiltIn = IsBuiltIn
    };
}

public static class EqPresetLibrary
{
    public const int BandCount = 10;

    public static readonly IReadOnlyList<double> DefaultFrequencies =
        [31.25, 62.5, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];

    public static double[] CreateFlatGains() => new double[BandCount];

    public static IReadOnlyList<EqPreset> BuiltInPresets { get; } =
    [
        Create("Płaski", 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
        Create("Rock", 0, 5, 4, 2, -1, -2, 0, 2, 4, 5, 4),
        Create("Pop", 0, -1, 1, 3, 4, 3, 1, -1, -2, -2, -1),
        Create("Jazz", 0, 3, 2, 1, 2, -1, -2, -1, 1, 2, 3),
        Create("Klasyczna", 0, 3, 2, 1, 0, 0, 0, -1, -2, -3, -4),
        Create("Basowy", 0, 8, 7, 6, 4, 1, -1, -2, -3, -3, -2),
        Create("Wokal", 0, -3, -2, 0, 2, 4, 5, 4, 2, 0, -1),
        Create("Filmowy", 0, 4, 3, 2, 1, 0, 1, 2, 3, 2, 1, 5),
        Create("Elektroniczna", 0, 5, 4, 2, 0, -1, 1, 2, 4, 5, 3),
        Create("Cicha noc", 0, 2, 1, 0, -1, -2, -2, -1, 0, 1, 1)
    ];

    private static EqPreset Create(string name, double preamp, params double[] gains)
    {
        var normalized = new double[BandCount];
        for (var i = 0; i < Math.Min(BandCount, gains.Length); i++)
        {
            normalized[i] = gains[i];
        }

        return new EqPreset
        {
            Name = name,
            PreampDb = preamp,
            Gains = normalized,
            Frequencies = DefaultFrequencies.ToArray(),
            IsBuiltIn = true
        };
    }

    public static string FormatFrequency(double hz) => hz >= 1000
        ? $"{hz / 1000.0:0.#}k"
        : $"{hz:0}";
}
