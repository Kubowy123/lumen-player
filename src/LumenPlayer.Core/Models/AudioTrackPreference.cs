namespace LumenPlayer.Core.Models;

public sealed class AudioTrackPreference
{
    public int TrackId { get; set; }
    public string? Language { get; set; }
    public string? Title { get; set; }
    public bool Enabled { get; set; }
    public double Volume { get; set; } = 1.0;
}

public sealed class AudioFileConfiguration
{
    public string Path { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    public List<AudioTrackPreference> Tracks { get; set; } = [];
}
