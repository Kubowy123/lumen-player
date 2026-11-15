using System.Text.Json.Serialization;
using LumenPlayer.Core.Helpers;

namespace LumenPlayer.Core.Models;

public sealed class PlaylistItem : ObservableObject
{
    private string _path = string.Empty;
    private string? _title;
    private double? _durationSeconds;
    private bool _isMissing;

    public Guid Id { get; init; } = Guid.NewGuid();

    public string Path
    {
        get => _path;
        set
        {
            if (SetProperty(ref _path, value))
            {
                OnPropertyChanged(nameof(FileName));
                OnPropertyChanged(nameof(DisplayTitle));
            }
        }
    }

    public string? Title
    {
        get => _title;
        set
        {
            if (SetProperty(ref _title, value))
            {
                OnPropertyChanged(nameof(DisplayTitle));
            }
        }
    }

    public double? DurationSeconds
    {
        get => _durationSeconds;
        set
        {
            if (SetProperty(ref _durationSeconds, value))
            {
                OnPropertyChanged(nameof(DurationDisplay));
            }
        }
    }

    public bool IsMissing
    {
        get => _isMissing;
        set => SetProperty(ref _isMissing, value);
    }

    [JsonIgnore]
    public string FileName => System.IO.Path.GetFileName(Path);

    [JsonIgnore]
    public string DisplayTitle => string.IsNullOrWhiteSpace(Title)
        ? System.IO.Path.GetFileNameWithoutExtension(Path)
        : Title!;

    [JsonIgnore]
    public string DurationDisplay => DurationSeconds is > 0
        ? Services.TimeFormatter.FormatDuration(DurationSeconds.Value)
        : "—";

    [JsonIgnore]
    public string Directory => System.IO.Path.GetDirectoryName(Path) ?? string.Empty;

    [JsonIgnore]
    public bool IsVideo => Services.SupportedFormats.VideoExtensions.Contains(System.IO.Path.GetExtension(Path));

    public override string ToString() => DisplayTitle;
}
