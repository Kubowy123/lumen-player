using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LumenPlayer.Integration;

/// <summary>Powiadomienie Eksploratora o zmianie skojarzeń plików.</summary>
public static class ShellNotifications
{
    private const int ShcneAssocChanged = 0x08000000;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

    public static void NotifyAssociationsChanged()
    {
        try
        {
            SHChangeNotify(ShcneAssocChanged, 0, IntPtr.Zero, IntPtr.Zero);
        }
        catch
        {
            // Powiadomienie jest wyłącznie optymalizacją — Explorer odświeży się sam.
        }
    }

    /// <summary>Otwiera ustawienia systemowe z listą domyślnych aplikacji.</summary>
    public static void OpenDefaultAppsSettings()
    {
        if (!TryStart("ms-settings:defaultapps?registeredAppUser=Lumen%20Player"))
        {
            TryStart("ms-settings:defaultapps");
        }
    }

    private static bool TryStart(string target)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            return true;
        }
        catch
        {
            return false;
        }
    }
}
