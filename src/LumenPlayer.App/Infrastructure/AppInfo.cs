using System.Reflection;
using System.Windows.Input;

namespace LumenPlayer.App.Infrastructure;

public static class AppInfo
{
    public const string Name = "Lumen Player";
    public const string Tagline = "Zaawansowany odtwarzacz multimedialny";
    public const string Version = "26.1.4";

    public static string VersionDisplay
    {
        get
        {
            var version = Assembly.GetExecutingAssembly().GetName().Version;
            return version is null ? Version : $"{version.Major}.{version.Minor}.{version.Build}";
        }
    }
}

public static class ShortcutFormatter
{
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

        try
        {
            var parsed = (KeyGesture?)new KeyGestureConverter().ConvertFromInvariantString(gesture);
            return parsed is null ? gesture : Format(parsed);
        }
        catch
        {
            return gesture!;
        }
    }

    public static string Format(KeyGesture gesture)
    {
        var parts = new List<string>(5);
        if (gesture.Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (gesture.Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (gesture.Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (gesture.Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(FriendlyKeys.TryGetValue(gesture.Key, out var friendly) ? friendly : gesture.Key.ToString());
        return string.Join(" + ", parts);
    }

    public static bool TryParse(string? gesture, out KeyGesture? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(gesture))
        {
            return false;
        }

        try
        {
            result = (KeyGesture?)new KeyGestureConverter().ConvertFromInvariantString(gesture);
            return result is not null;
        }
        catch
        {
            return false;
        }
    }

    public static bool Matches(string? gesture, Key key, ModifierKeys modifiers)
    {
        if (!TryParse(gesture, out var parsed) || parsed is null)
        {
            return false;
        }

        return parsed.Key == key && parsed.Modifiers == modifiers;
    }

    public static bool IsValid(Key key) =>
        key is not (Key.None or Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.System);

    public static Key NormalizeSpecialKey(Key key) => key == Key.System ? Key.System : key;
}
