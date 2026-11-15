using LumenPlayer.Core.Helpers;
using LumenPlayer.Core.Models;

namespace LumenPlayer.App.ViewModels;

/// <summary>Pasmo 10-pasmowego equalizera.</summary>
public sealed class EqBandViewModel : ObservableObject
{
    private readonly Action? _changed;
    private double _frequency;
    private double _gain;
    private bool _suppress;

    public EqBandViewModel(int index, double frequency, double gain, Action? changed = null)
    {
        Index = index;
        _frequency = frequency;
        _gain = gain;
        _changed = changed;
    }

    public int Index { get; }

    public string FrequencyLabel => EqPresetLibrary.FormatFrequency(Frequency);

    public double Frequency
    {
        get => _frequency;
        set
        {
            var clamped = Math.Clamp(Math.Round(value, 2), 20, 20000);
            if (SetProperty(ref _frequency, clamped))
            {
                OnPropertyChanged(nameof(FrequencyLabel));
                OnPropertyChanged(nameof(FrequencyDisplay));
                if (!_suppress) _changed?.Invoke();
            }
        }
    }

    public string FrequencyDisplay => $"{Frequency:0.#} Hz";

    public double Gain
    {
        get => _gain;
        set
        {
            var clamped = Math.Clamp(Math.Round(value, 1), -12, 12);
            if (SetProperty(ref _gain, clamped))
            {
                OnPropertyChanged(nameof(GainDisplay));
                if (!_suppress) _changed?.Invoke();
            }
        }
    }

    public string GainDisplay => Gain > 0.05 ? $"+{Gain:0.0}" : Gain < -0.05 ? $"{Gain:0.0}" : "0.0";
    public string GainDbDisplay => $"{GainDisplay} dB";

    public void SetValues(double gain, double frequency)
    {
        _suppress = true;
        try
        {
            Gain = gain;
            Frequency = frequency;
        }
        finally
        {
            _suppress = false;
        }
    }
}
