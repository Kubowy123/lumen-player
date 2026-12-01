namespace LumenPlayer.Integration;

/// <summary>
/// Dane produktu wspólne dla aplikacji i instalatora.
/// Wersję należy utrzymywać zgodną z <c>LumenPlayer.App.Infrastructure.AppInfo.Version</c>.
/// </summary>
public static class ProductInfo
{
    public const string Name = "Lumen Player";
    public const string Version = "26.1.5";
    public const string Publisher = "Lumen Player";
    public const string ExecutableName = "LumenPlayer.exe";
    public const string ShortcutName = "Lumen Player";
    public const string UninstallKeyName = "Lumen Player";
    public const string RegisteredApplicationName = "Lumen Player";

    public const string CapabilitiesKeyPath = @"Software\LumenPlayer\Capabilities";
    public const string RegistrationStateKeyPath = @"Software\LumenPlayer\Registration";
}
