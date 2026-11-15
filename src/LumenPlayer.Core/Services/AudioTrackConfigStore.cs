using LumenPlayer.Core.Models;

namespace LumenPlayer.Core.Services;

public sealed class AudioTrackConfigStore
{
    private sealed class ConfigurationFile
    {
        public List<AudioFileConfiguration> Files { get; set; } = [];
    }

    private readonly string _path;
    private readonly IAppLogger _logger;
    private readonly object _sync = new();
    private readonly ConfigurationFile _data;
    private const int MaxFiles = 500;

    public AudioTrackConfigStore(string path, IAppLogger logger)
    {
        _path = path;
        _logger = logger;
        _data = JsonFileStore.Load(path, new ConfigurationFile(), logger);
        _data.Files ??= [];
    }

    public AudioFileConfiguration? Get(string mediaPath)
    {
        lock (_sync)
        {
            return _data.Files
                .FirstOrDefault(f => string.Equals(f.Path, mediaPath, StringComparison.OrdinalIgnoreCase));
        }
    }

    public void Save(string mediaPath, IEnumerable<AudioTrackPreference> tracks)
    {
        lock (_sync)
        {
            var list = tracks.Select(t => new AudioTrackPreference
            {
                TrackId = t.TrackId,
                Language = t.Language,
                Title = t.Title,
                Enabled = t.Enabled,
                Volume = Math.Clamp(t.Volume, 0, 2)
            }).ToList();

            var existing = _data.Files.FirstOrDefault(f => string.Equals(f.Path, mediaPath, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                _data.Files.Add(new AudioFileConfiguration
                {
                    Path = mediaPath,
                    UpdatedUtc = DateTime.UtcNow,
                    Tracks = list
                });
            }
            else
            {
                existing.UpdatedUtc = DateTime.UtcNow;
                existing.Tracks = list;
            }

            if (_data.Files.Count > MaxFiles)
            {
                foreach (var file in _data.Files.OrderBy(f => f.UpdatedUtc).Take(_data.Files.Count - MaxFiles).ToList())
                {
                    _data.Files.Remove(file);
                }
            }

            JsonFileStore.Save(_path, _data, _logger);
        }
    }

    public void Remove(string mediaPath)
    {
        lock (_sync)
        {
            _data.Files.RemoveAll(f => string.Equals(f.Path, mediaPath, StringComparison.OrdinalIgnoreCase));
            JsonFileStore.Save(_path, _data, _logger);
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _data.Files.Clear();
            JsonFileStore.Save(_path, _data, _logger);
        }
    }
}
