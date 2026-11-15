namespace LumenPlayer.Core.Models;

public enum PlaybackStatus
{
    Empty,
    Opening,
    Playing,
    Paused,
    Stopped,
    Buffering,
    Ended,
    Error
}

public enum RepeatMode
{
    None,
    One,
    All
}

public enum TrackKind
{
    Video,
    Audio,
    Subtitle,
    Other
}

public enum SidePanelKind
{
    Playlist = 0,
    Image = 1,
    Audio = 2,
    Subtitles = 3,
    Info = 4,
    History = 5,
    Screenshots = 6
}

public enum HardwareDecodingMode
{
    AutoSafe,
    Auto,
    D3D11Va,
    Dxva2,
    None
}
