using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Tack.Core.Edge;
using Tack.Core.Geometry;
using Tack.Windows.Foreground;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Display;

/// <summary>
/// The top-level windows on screen, from the top of the z-order down, as
/// <see cref="FullScreenMonitors"/> sees them: shown, not cloaked (on another
/// virtual desktop, or an app suspended), and not of one process (Tack's own).
/// Asked of Windows each time, only when something prompts it; a walk of some
/// 300 windows takes a fraction of a millisecond. Their frames are in physical
/// px whatever the thread's DPI awareness, so read them per-monitor aware.
/// </summary>
static unsafe class WindowStack
{
    public static List<StackedWindow> Read(uint skipProcess)
    {
        var handles = new List<HWND>();
        var handle = GCHandle.Alloc(handles);
        try
        {
            PInvoke.EnumWindows(&Collect, (LPARAM)GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }
        var windows = new List<StackedWindow>();
        foreach (var hwnd in handles)
        {
            if (Seen(hwnd, skipProcess) is { } window)
            {
                windows.Add(window);
            }
        }
        return windows;
    }

    static StackedWindow? Seen(HWND hwnd, uint skipProcess)
    {
        if (!PInvoke.IsWindowVisible(hwnd) || WindowFacts.ProcessId(hwnd) == skipProcess || Cloaked(hwnd))
        {
            return null;
        }
        RECT r;
        // The visible frame: a window maximised on one monitor reaches a little way onto the next by its invisible borders.
        if (PInvoke.DwmGetWindowAttribute(hwnd, DWMWINDOWATTRIBUTE.DWMWA_EXTENDED_FRAME_BOUNDS, &r, (uint)sizeof(RECT)).Failed
            && !PInvoke.GetWindowRect(hwnd, &r))
        {
            return null;
        }
        var style = PInvoke.GetWindowLongPtr(hwnd, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
        var topmost = (PInvoke.GetWindowLongPtr(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE) & (nint)WINDOW_EX_STYLE.WS_EX_TOPMOST) != 0;
        var windowed = PInvoke.IsZoomed(hwnd) || (style & (nint)WINDOW_STYLE.WS_CAPTION) == (nint)WINDOW_STYLE.WS_CAPTION;
        return new StackedWindow(new Rect(r.left, r.top, r.right - r.left, r.bottom - r.top), topmost, windowed, WindowFacts.ClassName(hwnd));
    }

    static bool Cloaked(HWND hwnd)
    {
        uint cloaked = 0;
        return PInvoke.DwmGetWindowAttribute(hwnd, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &cloaked, sizeof(uint)).Succeeded && cloaked != 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static BOOL Collect(HWND hwnd, LPARAM data)
    {
        ((List<HWND>)GCHandle.FromIntPtr(data).Target!).Add(hwnd);
        return true;
    }
}
