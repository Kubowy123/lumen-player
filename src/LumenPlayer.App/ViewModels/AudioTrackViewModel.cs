using LumenPlayer.Core.Helpers;

namespace LumenPlayer.App.ViewModels;

/// <summary>Pojedyncza ścieżka audio w mikserze.</summary>
public sealed class AudioTrackViewModel : ObservableObject
{
    private readonly Action<AudioTrackViewModel>? _changed;
    private bool _isEnabled;
    private double _volume = 1.0;
    private bool _suppress;

    public AudioTrackViewModel(
        int trackId,
        string title,
        string language,
        string codec,
        string channels,
        bool isDefault,
        bool isCommentary,
        Action<AudioTrackViewModel>? changed = null)
    {
        TrackId = trackId;
        Title = title;
        Language = language;
        Codec = codec;
        Channels = channels;
        IsDefault = isDefault;
        IsCommentary = isCommentary;
        _changed = changed;
    }

    public int TrackId { get; }
    public string Title { get; }
    public string Language { get; }
    public string Codec { get; }
    public string Channels { get; }
    public bool IsDefault { get; }
    public bool IsCommentary { get; }

    public string DisplayTitle => IsCommentary ? $"{Title} (komentarz)" : Title;

    public string Details
    {
        get
        {
            var parts = new List<string>(4);
            if (!string.IsNullOrWhiteSpace(Language)) parts.Add(Language.ToUpperInvariant());
            if (!string.IsNullOrWhiteSpace(Codec)) parts.Add(Codec);
            if (!string.IsNullOrWhiteSpace(Channels)) parts.Add(Channels);
            if (IsDefault) parts.Add(LumenPlayer.Core.Localization.LocalizationService.Instance.T("domyślna"));
            return string.Join(" · ", parts);
        }
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (SetProperty(ref _isEnabled, value) && !_suppress)
            {
                _changed?.Invoke(this);
            }
        }
    }

    public double Volume
    {
        get => _volume;
        set
        {
            var clamped = Math.Clamp(Math.Round(value, 2), 0, 2);
            if (SetProperty(ref _volume, clamped))
            {
                OnPropertyChanged(nameof(VolumeDisplay));
                OnPropertyChanged(nameof(VolumePercent));
                if (!_suppress)
                {
                    _changed?.Invoke(this);
                }
            }
        }
    }

    public string VolumeDisplay => $"{Volume * 100:0}%";
    public double VolumePercent => Volume * 100;

    public void Initialize(bool enabled, double volume)
    {
        _suppress = true;
        try
        {
            IsEnabled = enabled;
            Volume = volume;
        }
        finally
        {
            _suppress = false;
        }
    }
}
