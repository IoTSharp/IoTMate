using System.Runtime.InteropServices;

namespace IoTMate.Core;

/// <summary>
/// Runtime information used by the desktop capability matrix.
/// </summary>
public sealed record ClientPlatformInfo(
    string OperatingSystem,
    string Architecture,
    string RuntimeIdentifier,
    bool NativeWindow,
    bool FolderPicker,
    bool InWindowNotifications,
    bool NativeTrayAdapter);

/// <summary>
/// Reports capabilities from the current process without probing or changing system settings.
/// </summary>
public static class ClientPlatformMatrix
{
    /// <summary>Returns the current platform capability row.</summary>
    public static ClientPlatformInfo Current
    {
        get
        {
            bool windows = OperatingSystem.IsWindows();
            bool linux = OperatingSystem.IsLinux();
            bool macos = OperatingSystem.IsMacOS();
            string operatingSystem = windows ? "Windows" : linux ? "Linux" : macos ? "macOS" : "Unknown";
            return new ClientPlatformInfo(
                operatingSystem,
                RuntimeInformation.OSArchitecture.ToString(),
                RuntimeInformation.RuntimeIdentifier,
                true,
                true,
                true,
                windows);
        }
    }
}
