using System.Text.Json;
using LumenPlayer.Core.Models;

namespace LumenPlayer.Engine.Mpv;

public static class MpvTrackParser
{
    public static IReadOnlyList<MediaTrackInfo> Parse(JsonElement? data)
    {
        var result = new List<MediaTrackInfo>();
        if (data is null || data.Value.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var item in data.Value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var kind = GetString(item, "type") switch
            {
                "video" => TrackKind.Video,
                "audio" => TrackKind.Audio,
                "sub" => TrackKind.Subtitle,
                _ => TrackKind.Other
            };

            if (kind == TrackKind.Other) continue;

            result.Add(new MediaTrackInfo
            {
                Id = GetInt(item, "id") ?? 0,
                Kind = kind,
                Title = GetString(item, "title"),
                Language = GetString(item, "lang"),
                Codec = GetString(item, "codec"),
                CodecDescription = GetString(item, "codec-desc"),
                Channels = GetInt(item, "audio-channels"),
                SampleRate = GetInt(item, "demux-samplerate"),
                Width = GetInt(item, "demux-w"),
                Height = GetInt(item, "demux-h"),
                Fps = GetDouble(item, "demux-fps"),
                IsDefault = GetBool(item, "default") ?? false,
                IsExternal = GetBool(item, "external") ?? false,
                IsSelected = GetBool(item, "selected") ?? false,
                IsImage = GetBool(item, "image") ?? false,
                IsCommentary = GetBool(item, "commentary") ?? false,
                IsHearingImpaired = GetBool(item, "hearing-impaired") ?? false,
                FfIndex = GetInt(item, "ff-index")
            });
        }

        return result;
    }

    private static string? GetString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var property)) return null;
        return property.ValueKind switch
        {
            JsonValueKind.String => property.GetString(),
            JsonValueKind.Number => property.ToString(),
            _ => null
        };
    }

    private static int? GetInt(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var property)) return null;
        if (property.ValueKind == JsonValueKind.Number && property.TryGetInt32(out var value)) return value;
        if (property.ValueKind == JsonValueKind.String && int.TryParse(property.GetString(), out value)) return value;
        return null;
    }

    private static double? GetDouble(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var property)) return null;
        if (property.ValueKind == JsonValueKind.Number) return property.GetDouble();
        if (property.ValueKind == JsonValueKind.String && double.TryParse(property.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value)) return value;
        return null;
    }

    private static bool? GetBool(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var property)) return null;
        return property.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String => property.GetString() is "yes" or "true",
            _ => null
        };
    }
}
