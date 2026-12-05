namespace LumenPlayer.Core.Helpers;

/// <summary>Kolor w przestrzeni HSV (odcień 0–360, nasycenie i jasność 0–1).</summary>
public readonly record struct HsvColor(double Hue, double Saturation, double Value);

/// <summary>
/// Konwersje kolorów używane przez wizualny wybór akcentu. Wydzielone do Core,
/// aby dały się przetestować bez zależności od WPF.
/// </summary>
public static class ColorMath
{
    public static HsvColor FromRgb(byte red, byte green, byte blue)
    {
        var r = red / 255.0;
        var g = green / 255.0;
        var b = blue / 255.0;

        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var delta = max - min;

        double hue;
        if (delta < 0.00001)
        {
            hue = 0;
        }
        else if (max == r)
        {
            hue = 60 * (((g - b) / delta) % 6);
        }
        else if (max == g)
        {
            hue = 60 * (((b - r) / delta) + 2);
        }
        else
        {
            hue = 60 * (((r - g) / delta) + 4);
        }

        if (hue < 0) hue += 360;

        var saturation = max <= 0.00001 ? 0 : delta / max;
        return new HsvColor(hue, saturation, max);
    }

    public static (byte Red, byte Green, byte Blue) ToRgb(HsvColor hsv)
    {
        var hue = ((hsv.Hue % 360) + 360) % 360;
        var saturation = Math.Clamp(hsv.Saturation, 0, 1);
        var value = Math.Clamp(hsv.Value, 0, 1);

        var chroma = value * saturation;
        var x = chroma * (1 - Math.Abs((hue / 60.0 % 2) - 1));
        var m = value - chroma;

        var (r, g, b) = hue switch
        {
            < 60 => (chroma, x, 0.0),
            < 120 => (x, chroma, 0.0),
            < 180 => (0.0, chroma, x),
            < 240 => (0.0, x, chroma),
            < 300 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x)
        };

        return (ToByte(r + m), ToByte(g + m), ToByte(b + m));
    }

    public static string ToHex(byte red, byte green, byte blue) =>
        $"#{red:X2}{green:X2}{blue:X2}";

    private static byte ToByte(double value) =>
        (byte)Math.Clamp(Math.Round(value * 255), 0, 255);
}
