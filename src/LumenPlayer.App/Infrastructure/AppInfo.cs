using System.Reflection;
using System.Windows.Input;

namespace LumenPlayer.App.Infrastructure;

public static class AppInfo
{
    public const string Name = "Lumen Player";
    public const string Tagline = "Zaawansowany odtwarzacz multimedialny";
    public const string Version = "26.3.1";

    public static string VersionDisplay
    {
        get
        {
            var version = Assembly.GetExecutingAssembly().GetName().Version;
            return version is null ? Version : $"{version.Major}.{version.Minor}.{version.Build}";
        }
    }
}

/// <summary>
/// Własny opis skrótu klawiszowego. WPF-owy <see cref="KeyGesture"/> odrzuca
/// litery i cyfry bez modyfikatora, przez co skróty takie jak „M” nie działały.
/// </summary>
public readonly record struct ShortcutGesture(Key Key, ModifierKeys Modifiers)
{
    public const ModifierKeys ModifierMask =
        ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt | ModifierKeys.Windows;
}

public static class ShortcutFormatter
{
    private static readonly KeyConverter KeyConverter = new();

    private static readonly Dictionary<Key, string> FriendlyKeys = new()
    {
        [Key.Space] = "Spacja",
        [Key.Left] = "←",
        [Key.Right] = "→",
        [Key.Up] = "↑",
        [Key.Down] = "↓",
        [Key.Enter] = "Enter",
        [Key.Escape] = "Esc",
        [Key.Back] = "Backspace",
        [Key.Tab] = "Tab",
        [Key.OemComma] = ",",
        [Key.OemPeriod] = ".",
        [Key.OemPlus] = "+",
        [Key.OemMinus] = "-",
        [Key.OemOpenBrackets] = "[",
        [Key.OemCloseBrackets] = "]",
        [Key.OemQuestion] = "/",
        [Key.OemSemicolon] = ";",
        [Key.OemQuotes] = "'",
        [Key.OemTilde] = "`",
        [Key.PageUp] = "PgUp",
        [Key.PageDown] = "PgDn"
    };

    public static string ToStorage(Key key, ModifierKeys modifiers)
    {
        var parts = new List<string>(4);
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(key.ToString());
        return string.Join("+", parts);
    }

    public static string Format(string? gesture)
    {
        if (string.IsNullOrWhiteSpace(gesture))
        {
            return "—";
        }

        return TryParse(gesture, out var parsed) && parsed is { } value
            ? Format(value)
            : gesture!;
    }

    public static string Format(ShortcutGesture gesture)
    {
        var parts = new List<string>(5);
        if (gesture.Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (gesture.Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (gesture.Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (gesture.Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(FriendlyKeys.TryGetValue(gesture.Key, out var friendly) ? friendly : gesture.Key.ToString());
        return string.Join(" + ", parts);
    }

    public static bool TryParse(string? gesture, out ShortcutGesture? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(gesture))
        {
            return false;
        }

        var tokens = gesture.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
        {
            return false;
        }

        var modifiers = ModifierKeys.None;
        for (var i = 0; i < tokens.Length - 1; i++)
        {
            switch (tokens[i].ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    modifiers |= ModifierKeys.Control;
                    break;
                case "shift":
                    modifiers |= ModifierKeys.Shift;
                    break;
                case "alt":
                    modifiers |= ModifierKeys.Alt;
                    break;
                case "win":
                case "windows":
                    modifiers |= ModifierKeys.Windows;
                    break;
                default:
                    return false;
            }
        }

        Key key;
        try
        {
            key = KeyConverter.ConvertFromInvariantString(tokens[^1]) is Key parsed ? parsed : Key.None;
        }
        catch
        {
            return false;
        }

        if (!IsValid(key))
        {
            return false;
        }

        result = new ShortcutGesture(key, modifiers & ShortcutGesture.ModifierMask);
        return true;
    }

    public static bool Matches(string? gesture, Key key, ModifierKeys modifiers)
    {
        return TryParse(gesture, out var parsed) && parsed is { } value
            && value.Key == key
            && value.Modifiers == (modifiers & ShortcutGesture.ModifierMask);
    }

    public static bool IsValid(Key key) =>
        key is not (Key.None or Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.System);

    public static Key NormalizeSpecialKey(Key key) => key == Key.System ? Key.System : key;
}
