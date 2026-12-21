using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Tack.Core.Edge;
using Tack.Core.Geometry;
using Tack.Windows.Capture;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Display;

/// <summary>The monitors, asked of Windows each time, so a change of displays needs no bookkeeping.</summary>
public static unsafe class Monitors
{
    /// <summary>The monitor holding the point, or the nearest one.</summary>
    public static Monitor At(int x, int y) =>
        Of(PInvoke.MonitorFromPoint(new System.Drawing.Point(x, y), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST));

    /// <summary>The monitor holding most of <paramref name="window"/>, or the nearest one.</summary>
    public static Monitor Of(nint window) => Of(PInvoke.MonitorFromWindow((HWND)window, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST));

    static Monitor Of(HMONITOR monitor)
    {
        var info = Info(monitor);
        double scale = PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var dpi, out _).Succeeded && dpi > 0
            ? dpi / 96.0
            : 1.0;
        return new Monitor(ToRect(info.rcWork), ToRect(info.rcMonitor), scale);
    }

    /// <summary>Every monitor, whole.</summary>
    public static List<Rect> All()
    {
        var rects = new List<Rect>();
        var handle = GCHandle.Alloc(rects);
        try
        {
            PInvoke.EnumDisplayMonitors(HDC.Null, null, &Collect, (LPARAM)GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }
        return rects;
    }

    /// <summary>
    /// Whether the monitor holding the point (or the nearest one) has a
    /// full-screen app in front (<see cref="FullScreenMonitors"/>), or Windows
    /// is in presentation mode; Tack then does not reveal there on its own.
    /// Each monitor is asked on its own: unlike SHQueryUserNotificationState,
    /// which the shell answers for the main monitor only. Physical px, asked
    /// per-monitor aware whatever the thread, as the windows' visible frames are.
    /// </summary>
    public static bool FullScreenAt(int x, int y) => FullScreenAt(x, y, (uint)Environment.ProcessId);

    /// <summary>As <see cref="FullScreenAt(int, int)"/>, passing over the windows of <paramref name="skipProcess"/> rather than Tack's.</summary>
    internal static bool FullScreenAt(int x, int y, uint skipProcess) =>
        Presenting() || ThreadDpi.PerMonitorAware(() => FullScreenMonitors.Of([At(x, y).Bounds], WindowStack.Read(skipProcess))).Count > 0;

    /// <summary>Every monitor (whole, physical px) with a full-screen app in front (<see cref="FullScreenMonitors"/>).</summary>
    public static List<Rect> FullScreen() => FullScreen((uint)Environment.ProcessId);

    /// <summary>As <see cref="FullScreen()"/>, passing over the windows of <paramref name="skipProcess"/> rather than Tack's.</summary>
    internal static List<Rect> FullScreen(uint skipProcess) =>
        ThreadDpi.PerMonitorAware(() => FullScreenMonitors.Of(All(), WindowStack.Read(skipProcess)));

    /// <summary>Presentation mode is on, which asks for quiet on every monitor.</summary>
    static bool Presenting() =>
        PInvoke.SHQueryUserNotificationState(out var state).Succeeded && state == QUERY_USER_NOTIFICATION_STATE.QUNS_PRESENTATION_MODE;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static BOOL Collect(HMONITOR monitor, HDC dc, RECT* clip, LPARAM data)
    {
        var rects = (List<Rect>)GCHandle.FromIntPtr(data).Target!;
        rects.Add(ToRect(Info(monitor).rcMonitor));
        return true;
    }

    static MONITORINFO Info(HMONITOR monitor)
    {
        var info = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
        PInvoke.GetMonitorInfo(monitor, &info);
        return info;
    }

    static Rect ToRect(RECT r) => new(r.left, r.top, r.right - r.left, r.bottom - r.top);
}
