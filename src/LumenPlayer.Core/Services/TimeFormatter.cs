using System.Globalization;
using LumenPlayer.Core.Localization;

namespace LumenPlayer.Core.Services;

public static class TimeFormatter
{
    public static string FormatDuration(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0)
        {
            return "0:00";
        }

        var total = (long)Math.Floor(seconds);
        var hours = total / 3600;
        var minutes = total % 3600 / 60;
        var secs = total % 60;
        return hours > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours}:{minutes:00}:{secs:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{minutes}:{secs:00}");
    }

    public static string FormatPosition(double? seconds) => seconds is null or < 0
        ? "0:00"
        : FormatDuration(seconds.Value);

    public static string FormatTimestamp(double seconds)
    {
        if (double.IsNaN(seconds) || seconds < 0)
        {
            return "00:00:00.000";
        }

        var span = TimeSpan.FromSeconds(seconds);
        return string.Create(CultureInfo.InvariantCulture,
            $"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}.{span.Milliseconds:000}");
    }

    public static string FormatFileSize(long? bytes)
    {
        if (bytes is null or <= 0)
        {
            return "—";
        }

        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var value = (double)bytes.Value;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return string.Create(CultureInfo.InvariantCulture, $"{value:0.##} {units[unit]}");
    }

    public static string FormatSpeed(double speed)
        => string.Create(CultureInfo.InvariantCulture, $"{speed:0.##}×");

    public static string FormatZoom(double percent)
        => string.Create(CultureInfo.InvariantCulture, $"{percent:0}%");

    public static string FormatRelativeDate(DateTime localDateTime)
    {
        var today = DateTime.Today;
        var date = localDateTime.Date;
        var time = localDateTime.ToString("HH:mm", CultureInfo.InvariantCulture);
        if (date == today)
        {
            return LocalizationService.Instance.F("dziś, {0}", time);
        }

        if (date == today.AddDays(-1))
        {
            return LocalizationService.Instance.F("wczoraj, {0}", time);
        }

        var culture = LocalizationService.Instance.IsEnglish
            ? new CultureInfo("en-US")
            : new CultureInfo("pl-PL");
        if (date.Year == today.Year)
        {
            return localDateTime.ToString("d MMMM, HH:mm", culture);
        }

        return localDateTime.ToString("d MMMM yyyy, HH:mm", culture);
    }

    public static bool TryParseTime(string? input, out double seconds)
    {
        seconds = 0;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        input = input.Trim();
        var parts = input.Split(':');
        if (parts.Length is < 1 or > 3)
        {
            return false;
        }

        double total = 0;
        foreach (var part in parts)
        {
            if (!double.TryParse(part.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                return false;
            }

            total = total * 60 + value;
        }

        seconds = Math.Max(0, total);
        return true;
    }

    public static bool TryParseSpeed(string? input, out double speed)
    {
        speed = 1;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var normalized = input.Trim().Replace(',', '.').Replace("x", "", StringComparison.OrdinalIgnoreCase)
            .Replace("×", "", StringComparison.OrdinalIgnoreCase);
        if (!double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return false;
        }

        value = Math.Clamp(value, 0.25, 4.0);
        speed = Math.Round(value, 2);
        return true;
    }

    public static double ClampSpeed(double speed) => Math.Clamp(Math.Round(speed, 2), 0.25, 4.0);

    public static double ClampVolume(double volume) => Math.Clamp(Math.Round(volume), 0, 130);
}
