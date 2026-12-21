using Tack.Core.Edge;
using Tack.Core.Geometry;
using Tack.Windows.Capture;
using Tack.Windows.Display;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Tests.Display;

/// <summary>
/// Full screen as Windows has it, with windows of the test's own. A window
/// filling a real monitor is a full-screen app to the shell too, so the
/// windows here fill a monitor that is not there, off every screen, where no
/// other window is; one test fills a real monitor, only when asked for.
/// Per-monitor aware, so Windows speaks in physical px throughout, as to Tack.
/// </summary>
public sealed unsafe class WindowStackTests
{
    static readonly Rect s_nowhere = new(-24000, -24000, 1280, 720);

    [Fact]
    public void A_window_of_its_own_is_full_screen_while_it_fills_the_monitor_without_a_title_bar_and_in_front() => ThreadDpi.PerMonitorAware(() =>
    {
        var app = Make(WINDOW_STYLE.WS_OVERLAPPEDWINDOW, new Rect(s_nowhere.X + 100, s_nowhere.Y + 100, 800, 600));
        var front = HWND.Null;
        try
        {
            Assert.False(FullScreen(s_nowhere));
            // As a browser's F11 does it: the title bar off, then the whole monitor.
            Restyle(app, WINDOW_STYLE.WS_POPUP, s_nowhere);
            Assert.True(FullScreen(s_nowhere));
            // Tack passes over its own windows.
            Assert.Empty(FullScreenMonitors.Of([s_nowhere], WindowStack.Read((uint)Environment.ProcessId)));

            // A window come in front of it there takes the monitor back, unless it is topmost and small.
            front = Make(WINDOW_STYLE.WS_POPUP, new Rect(s_nowhere.X + 900, s_nowhere.Y + 400, 320, 180));
            Assert.False(FullScreen(s_nowhere));
            PInvoke.SetWindowPos(front, HWND.HWND_TOPMOST, 0, 0, 0, 0,
                SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
            Assert.True(FullScreen(s_nowhere));

            // Back to a window, as F11 again.
            Restyle(app, WINDOW_STYLE.WS_OVERLAPPEDWINDOW, new Rect(s_nowhere.X + 100, s_nowhere.Y + 100, 800, 600));
            Assert.False(FullScreen(s_nowhere));
        }
        finally
        {
            PInvoke.DestroyWindow(front);
            PInvoke.DestroyWindow(app);
        }
        return 0;
    });

    // Explicit: a window of its own, all but invisible and never activated,
    // fills the last monitor for a moment, which the shell takes for a
    // full-screen app; so it runs only when asked for (dotnet test -- --explicit on).
    [Fact(Explicit = true)]
    public void A_window_filling_a_real_monitor_makes_it_full_screen_until_it_goes() => ThreadDpi.PerMonitorAware(() =>
    {
        var monitor = Monitors.All()[^1];
        var app = Make(WINDOW_STYLE.WS_POPUP, monitor, seeThrough: true);
        try
        {
            Assert.True(Monitors.FullScreenAt(monitor.X + monitor.W / 2, monitor.Y, skipProcess: 0));
            Assert.Contains(monitor, Monitors.FullScreen(skipProcess: 0));
        }
        finally
        {
            PInvoke.DestroyWindow(app);
        }
        Assert.False(Monitors.FullScreenAt(monitor.X + monitor.W / 2, monitor.Y, skipProcess: 0));
        return 0;
    });

    static bool FullScreen(Rect monitor) => FullScreenMonitors.Of([monitor], WindowStack.Read(0)).Count > 0;

    /// <summary>
    /// A window shown in front without being activated. <paramref name="seeThrough"/>:
    /// all but invisible (a constant alpha of 1) and clicked through.
    /// </summary>
    static HWND Make(WINDOW_STYLE style, Rect at, bool seeThrough = false)
    {
        var extended = seeThrough ? WINDOW_EX_STYLE.WS_EX_LAYERED | WINDOW_EX_STYLE.WS_EX_TRANSPARENT | WINDOW_EX_STYLE.WS_EX_NOACTIVATE : 0;
        HWND hwnd;
        fixed (char* name = "STATIC")
        {
            hwnd = PInvoke.CreateWindowEx(extended, name, null, style, at.X, at.Y, at.W, at.H, HWND.Null, HMENU.Null, HINSTANCE.Null, null);
        }
        Assert.False(hwnd.IsNull);
        if (seeThrough)
        {
            PInvoke.SetLayeredWindowAttributes(hwnd, default, 1, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA);
        }
        PInvoke.ShowWindow(hwnd, SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE);
        return hwnd;
    }

    static void Restyle(HWND hwnd, WINDOW_STYLE style, Rect to)
    {
        PInvoke.SetWindowLongPtr(hwnd, WINDOW_LONG_PTR_INDEX.GWL_STYLE, (nint)(style | WINDOW_STYLE.WS_VISIBLE));
        PInvoke.SetWindowPos(hwnd, HWND.Null, to.X, to.Y, to.W, to.H,
            SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_FRAMECHANGED);
    }
}
