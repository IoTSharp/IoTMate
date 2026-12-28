using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia.Controls;

namespace IoTMate.ClientApp;

/// <summary>
/// Provides a small native tray adapter on Windows and an explicit unavailable state elsewhere.
/// </summary>
internal sealed class ClientTrayCoordinator : IDisposable
{
    private WindowsTrayIcon? _windowsTray;

    /// <summary>Whether a native tray icon is currently installed.</summary>
    public bool IsAvailable => OperatingSystem.IsWindows() && _windowsTray?.IsStarted == true;

    /// <summary>Installs the platform tray adapter for a window.</summary>
    public void Initialize(Window window, Action restore)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(restore);
        if (!OperatingSystem.IsWindows())
            return;

        _windowsTray = new WindowsTrayIcon(restore);
        if (!_windowsTray.TryStart())
        {
            _windowsTray.Dispose();
            _windowsTray = null;
        }
    }

    /// <summary>Removes the tray icon if one was installed.</summary>
    public void Dispose()
    {
        if (OperatingSystem.IsWindows())
            _windowsTray?.Dispose();
        _windowsTray = null;
    }
}

[SupportedOSPlatform("windows")]
internal sealed class WindowsTrayIcon : IDisposable
{
    private const uint NotifyIconMessage = 0x8000 + 31;
    private const uint NotifyIconAdd = 0;
    private const uint NotifyIconDelete = 2;
    private const uint NotifyIconMessageFlag = 1;
    private const uint NotifyIconIconFlag = 2;
    private const uint NotifyIconTipFlag = 4;
    private const uint LeftButtonUp = 0x0202;
    private const uint RightButtonUp = 0x0205;
    private const int WindowProcedureIndex = -4;
    private readonly Action _restore;
    private readonly WindowProcedure _windowProcedure;
    private IntPtr _windowHandle;
    private IntPtr _previousWindowProcedure;
    private bool _disposed;

    public WindowsTrayIcon(Action restore)
    {
        _restore = restore;
        _windowProcedure = WindowProc;
    }

    public bool IsStarted { get; private set; }

    public bool TryStart()
    {
        if (_disposed)
            return false;

        _windowHandle = CreateWindowExW(
            0,
            "STATIC",
            "IoTMate Tray",
            0,
            0,
            0,
            0,
            0,
            new IntPtr(-3),
            IntPtr.Zero,
            IntPtr.Zero,
            IntPtr.Zero);
        if (_windowHandle == IntPtr.Zero)
            return false;

        _previousWindowProcedure = SetWindowLongPtrW(
            _windowHandle,
            WindowProcedureIndex,
            Marshal.GetFunctionPointerForDelegate(_windowProcedure));

        var data = CreateNotifyIconData();
        IsStarted = Shell_NotifyIconW(NotifyIconAdd, ref data);
        if (!IsStarted)
        {
            DestroyWindow(_windowHandle);
            _windowHandle = IntPtr.Zero;
        }
        return IsStarted;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_windowHandle != IntPtr.Zero)
        {
            var data = CreateNotifyIconData();
            Shell_NotifyIconW(NotifyIconDelete, ref data);
            if (_previousWindowProcedure != IntPtr.Zero)
                SetWindowLongPtrW(_windowHandle, WindowProcedureIndex, _previousWindowProcedure);
            DestroyWindow(_windowHandle);
            _windowHandle = IntPtr.Zero;
        }
        IsStarted = false;
    }

    private NotifyIconData CreateNotifyIconData()
        => new()
        {
            Size = (uint)Marshal.SizeOf<NotifyIconData>(),
            WindowHandle = _windowHandle,
            Identifier = 1,
            Flags = NotifyIconMessageFlag | NotifyIconIconFlag | NotifyIconTipFlag,
            CallbackMessage = NotifyIconMessage,
            IconHandle = LoadIconW(IntPtr.Zero, new IntPtr(32512)),
            Tip = "IoTMate 本地工程客户端",
        };

    private IntPtr WindowProc(IntPtr windowHandle, uint message, IntPtr wParam, IntPtr lParam)
    {
        uint mouseMessage = unchecked((uint)lParam.ToInt64());
        if (message == NotifyIconMessage && (mouseMessage == LeftButtonUp || mouseMessage == RightButtonUp))
            _restore();
        return DefWindowProcW(windowHandle, message, wParam, lParam);
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate IntPtr WindowProcedure(IntPtr windowHandle, uint message, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint Size;
        public IntPtr WindowHandle;
        public uint Identifier;
        public uint Flags;
        public uint CallbackMessage;
        public IntPtr IconHandle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Tip;
        public uint State;
        public uint StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Info;
        public uint TimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string InfoTitle;
        public uint InfoFlags;
        public Guid GuidItem;
        public IntPtr BalloonIconHandle;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateWindowExW", ExactSpelling = true)]
    private static extern IntPtr CreateWindowExW(
        uint extendedStyle,
        string className,
        string windowName,
        uint style,
        int x,
        int y,
        int width,
        int height,
        IntPtr parent,
        IntPtr menu,
        IntPtr instance,
        IntPtr parameter);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", ExactSpelling = true)]
    private static extern IntPtr SetWindowLongPtrW(IntPtr windowHandle, int index, IntPtr newValue);

    [DllImport("user32.dll", EntryPoint = "DefWindowProcW", ExactSpelling = true)]
    private static extern IntPtr DefWindowProcW(IntPtr windowHandle, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", EntryPoint = "DestroyWindow", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(IntPtr windowHandle);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "LoadIconW", ExactSpelling = true)]
    private static extern IntPtr LoadIconW(IntPtr instance, IntPtr resourceId);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "Shell_NotifyIconW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIconW(uint message, ref NotifyIconData data);
}
