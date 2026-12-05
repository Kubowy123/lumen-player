using System.Security.Cryptography;
using System.Text;

namespace LumenPlayer.Core.Transcription;

/// <summary>
/// Nazewnictwo i sprawdzanie plików napisów przygotowanych przed odtwarzaniem.
/// Ścieżka jest deterministyczna (nazwa materiału + skrót pełnej ścieżki), więc
/// kolejne otwarcie tego samego pliku od razu korzysta z gotowych napisów.
/// </summary>
public static class PreTranscriptionCache
{
    public const string Suffix = ".pre.srt";

    public static string BuildSubtitlePath(string directory, string mediaPath)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("Katalog napisów nie może być pusty.", nameof(directory));
        }

        if (string.IsNullOrWhiteSpace(mediaPath))
        {
            throw new ArgumentException("Ścieżka materiału nie może być pusta.", nameof(mediaPath));
        }

        var name = Path.GetFileNameWithoutExtension(mediaPath);
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(invalid, '_');
        }

        if (name.Length > 80)
        {
            name = name[..80];
        }

        var fullPath = Path.GetFullPath(mediaPath).ToUpperInvariant();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fullPath)))[..8];
        return Path.Combine(directory, $"{name}.{hash}{Suffix}");
    }

    public static bool IsFresh(string subtitlePath, string mediaPath)
    {
        try
        {
            var subtitle = new FileInfo(subtitlePath);
            var media = new FileInfo(mediaPath);
            if (!subtitle.Exists || !media.Exists || subtitle.Length < 16)
            {
                return false;
            }

            return subtitle.LastWriteTimeUtc >= media.LastWriteTimeUtc;
        }
        catch
        {
            return false;
        }
    }
}
