using System.Globalization;
using System.Text.Json;

namespace LumenPlayer.Engine.Mpv;

public static class MpvJson
{
    public static double? ToDouble(JsonElement? element)
    {
        if (element is null || element.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        var value = element.Value;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String &&
            double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out number))
        {
            return number;
        }

        return null;
    }

    public static int? ToInt(JsonElement? element)
    {
        var number = ToDouble(element);
        return number is null ? null : (int)Math.Round(number.Value);
    }

    public static long? ToLong(JsonElement? element)
    {
        var number = ToDouble(element);
        return number is null ? null : (long)Math.Round(number.Value);
    }

    public static bool? ToBool(JsonElement? element)
    {
        if (element is null || element.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        var value = element.Value;
        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number => value.GetDouble() != 0,
            JsonValueKind.String => value.GetString() switch
            {
                "yes" or "true" or "1" => true,
                "no" or "false" or "0" => false,
                _ => null
            },
            _ => null
        };
    }

    public static string? ToStringValue(JsonElement? element)
    {
        if (element is null || element.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        return element.Value.ValueKind == JsonValueKind.String
            ? element.Value.GetString()
            : element.Value.ToString();
    }

    public static string FormatNumber(double value)
        => value.ToString("0.####", CultureInfo.InvariantCulture);

    public static string FormatSeconds(double value)
        => value.ToString("0.###", CultureInfo.InvariantCulture);
}
