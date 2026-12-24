namespace IoTMate.Client;

/// <summary>
/// Native window options shared by platform adapters.
/// </summary>
public sealed record NativeWindowOptions
{
    /// <summary>Window title.</summary>
    public string Title { get; init; } = "IoTMate";

    /// <summary>Initial width in device-independent pixels where supported.</summary>
    public int Width { get; init; } = 1440;

    /// <summary>Initial height in device-independent pixels where supported.</summary>
    public int Height { get; init; } = 920;

    /// <summary>Whether the window starts maximized.</summary>
    public bool StartMaximized { get; init; } = true;
}

/// <summary>
/// Platform capability information reported by a native client.
/// </summary>
public sealed record NativeUiCapabilities(
    string Platform,
    bool NativeWindow,
    bool NativeControls,
    bool NativeAotCandidate,
    IReadOnlyList<string> Gaps);

/// <summary>
/// Common entry point for a platform-native IoTMate host.
/// </summary>
public interface INativeClientHost
{
    /// <summary>Returns the capabilities proven by this platform adapter.</summary>
    NativeUiCapabilities Capabilities { get; }

    /// <summary>Runs the native window loop until the user closes the application.</summary>
    void Run(NativeWindowOptions options);
}
