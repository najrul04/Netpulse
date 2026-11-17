using System.Runtime.InteropServices;
using System.Windows;

namespace NetSpeedMeter.Helpers;

public static class NativeWindowHelper
{
    private const int ExtendedStyleIndex = -20;
    private const long ToolWindowStyle = 0x00000080;
    private const long TransparentStyle = 0x00000020;
    private const long NoActivateStyle = 0x08000000;
    private const uint MonitorDefaultToNull = 0;
    private const uint MonitorDefaultToNearest = 2;
    private const uint AppBarGetTaskbarPosition = 0x00000005;
    private const uint SetWindowPosNoSize = 0x0001;
    private const uint SetWindowPosNoMove = 0x0002;
    private const uint SetWindowPosNoZOrder = 0x0004;
    private const uint SetWindowPosNoActivate = 0x0010;
    private const uint SetWindowPosFrameChanged = 0x0020;
    private const int ClassNameBufferLength = 64;
    private const int DwmUseImmersiveDarkModeAttribute = 20;
    private const uint AnyProcessIdentifier = uint.MaxValue;
    private static readonly IntPtr TopmostInsertAfter = new(-1);
    private static readonly string[] DesktopShellClassNames = ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd"];

    /// <summary>The taskbar rectangle in physical pixels, or null when it cannot be found.</summary>
    public static Rect? GetTaskbarBoundsInPixels()
    {
        var data = new AppBarData { Size = Marshal.SizeOf<AppBarData>() };
        if (SHAppBarMessage(AppBarGetTaskbarPosition, ref data) == UIntPtr.Zero)
        {
            return null;
        }

        var bounds = data.Bounds;
        return new Rect(bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top);
    }

    /// <summary>The taskbar is itself topmost and comes to the front when clicked, so a bar on it must re-claim the top.</summary>
    public static void ReassertTopmost(IntPtr windowHandle)
    {
        if (windowHandle != IntPtr.Zero)
        {
            SetWindowPos(windowHandle, TopmostInsertAfter, 0, 0, 0, 0, SetWindowPosNoMove | SetWindowPosNoSize | SetWindowPosNoActivate);
        }
    }

    /// <summary>True when the window in front fills its whole monitor, such as a fullscreen video or game.</summary>
    public static bool IsFullscreenAppInForeground(IntPtr ownWindowHandle)
    {
        var foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero || foreground == ownWindowHandle || IsDesktopShellWindow(foreground))
        {
            return false;
        }

        var monitor = MonitorFromWindow(foreground, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info) || !GetWindowRect(foreground, out var windowBounds))
        {
            return false;
        }

        return windowBounds.Left <= info.Monitor.Left
            && windowBounds.Top <= info.Monitor.Top
            && windowBounds.Right >= info.Monitor.Right
            && windowBounds.Bottom >= info.Monitor.Bottom;
    }

    private static bool IsDesktopShellWindow(IntPtr windowHandle)
    {
        var className = new char[ClassNameBufferLength];
        var length = GetClassName(windowHandle, className, className.Length);
        var name = new string(className, 0, Math.Max(0, length));
        return DesktopShellClassNames.Contains(name, StringComparer.Ordinal);
    }

    /// <summary>Tool window keeps the bar out of Alt+Tab; no-activate stops it stealing focus.</summary>
    public static void ApplyOverlayStyles(IntPtr windowHandle) =>
        UpdateExtendedStyle(windowHandle, ToolWindowStyle | NoActivateStyle, enable: true);

    public static void SetClickThrough(IntPtr windowHandle, bool isClickThrough) =>
        UpdateExtendedStyle(windowHandle, TransparentStyle, isClickThrough);

    /// <summary>Gives a normal window a dark or light title bar to match its content. Older Windows builds ignore it.</summary>
    public static void SetDarkTitleBar(IntPtr windowHandle, bool isDark)
    {
        if (windowHandle == IntPtr.Zero)
        {
            return;
        }

        var isEnabled = isDark ? 1 : 0;
        _ = DwmSetWindowAttribute(windowHandle, DwmUseImmersiveDarkModeAttribute, ref isEnabled, sizeof(int));

        // Without a frame change an open window keeps its old title bar colour until it is next activated.
        SetWindowPos(windowHandle, IntPtr.Zero, 0, 0, 0, 0,
            SetWindowPosNoMove | SetWindowPosNoSize | SetWindowPosNoZOrder | SetWindowPosNoActivate | SetWindowPosFrameChanged);
    }

    /// <summary>
    /// Called by a second copy, which the user just started and so may take the foreground, to pass that
    /// right on: without it Windows only flashes the running copy's window instead of bringing it to the front.
    /// </summary>
    public static void AllowAnyProcessToTakeForeground() => _ = AllowSetForegroundWindow(AnyProcessIdentifier);

    public static bool IsOnAnyMonitor(IntPtr windowHandle)
    {
        if (!GetWindowRect(windowHandle, out var bounds))
        {
            return true;
        }

        return MonitorFromRect(ref bounds, MonitorDefaultToNull) != IntPtr.Zero;
    }

    /// <summary>Work area, in physical pixels, of the monitor nearest to the window.</summary>
    public static Rect GetWorkAreaInPixels(IntPtr windowHandle)
    {
        var monitor = MonitorFromWindow(windowHandle, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info))
        {
            return SystemParameters.WorkArea;
        }

        var area = info.WorkArea;
        return new Rect(area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top);
    }

    private static void UpdateExtendedStyle(IntPtr windowHandle, long styleFlags, bool enable)
    {
        if (windowHandle == IntPtr.Zero)
        {
            return;
        }

        var current = GetWindowLongPtr(windowHandle, ExtendedStyleIndex).ToInt64();
        var updated = enable ? current | styleFlags : current & ~styleFlags;
        if (updated != current)
        {
            SetWindowLongPtr(windowHandle, ExtendedStyleIndex, new IntPtr(updated));
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect WorkArea;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AppBarData
    {
        public int Size;
        public IntPtr WindowHandle;
        public uint CallbackMessage;
        public uint Edge;
        public NativeRect Bounds;
        public IntPtr Parameter;
    }

    [DllImport("shell32.dll")]
    private static extern UIntPtr SHAppBarMessage(uint message, ref AppBarData data);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr windowHandle, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(uint processId);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr windowHandle, int attribute, ref int value, int size);

    [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr windowHandle, [Out] char[] className, int maxCount);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr windowHandle, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr windowHandle, int index, IntPtr newValue);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr windowHandle, out NativeRect rect);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromRect(ref NativeRect rect, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr windowHandle, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}
