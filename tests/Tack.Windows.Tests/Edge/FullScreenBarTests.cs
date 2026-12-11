using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Tack.Core.Geometry;
using Tack.Windows.Display;
using Tack.Windows.Edge;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Tests.Edge;

/// <summary>The appbar that hears full-screen apps come and go, registered for a window of the test's own.</summary>
[Collection("EdgeStrips")]
public sealed unsafe class FullScreenBarTests
{
    [Fact]
    public void Registered_it_takes_no_room_and_removed_it_is_gone()
    {
        var before = WorkAreas();
        var window = Window(0, 0, 0, 0);
        try
        {
            var bar = new FullScreenBar(window) { On = true };
            Assert.True(bar.On);
            Assert.True(Registered(window));
            Assert.Equal(before, WorkAreas());

            bar.On = false;
            Assert.False(Registered(window));
            Assert.Equal(before, WorkAreas());
        }
        finally
        {
            PInvoke.DestroyWindow(window);
        }
    }

    [Fact]
    public void When_Explorer_starts_again_it_is_registered_anew_and_an_appbar_that_was_off_stays_off()
    {
        var window = Window(0, 0, 0, 0);
        try
        {
            var bar = new FullScreenBar(window);
            bar.Renew();
            Assert.False(bar.On || Registered(window));

            bar.On = true;
            bar.Renew();
            Assert.True(bar.On);
            Assert.True(Registered(window));
            bar.On = false;
        }
        finally
        {
            PInvoke.DestroyWindow(window);
        }
    }

    [Fact]
    public void One_the_shell_did_not_take_is_registered_when_Explorer_starts_again()
    {
        var window = Window(0, 0, 0, 0);
        var data = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>(), hWnd = window };
        try
        {
            // Already the shell's, the window takes no second registration: the bar's own fails, as with an Explorer starting again.
            Assert.NotEqual(0u, (uint)PInvoke.SHAppBarMessage(PInvoke.ABM_NEW, ref data));
            var bar = new FullScreenBar(window) { On = true };
            PInvoke.SHAppBarMessage(PInvoke.ABM_REMOVE, ref data);
            Assert.True(bar.On, "still wanted");
            Assert.False(Registered(window));

            bar.Renew();
            Assert.True(Registered(window));
            bar.On = false;
            Assert.False(Registered(window));
        }
        finally
        {
            PInvoke.SHAppBarMessage(PInvoke.ABM_REMOVE, ref data);
            PInvoke.DestroyWindow(window);
        }
    }

    // Explicit: a window of its own covers the main monitor for about a second
    // and takes the foreground, so it runs only when asked for
    // (dotnet test -- --explicit on), with nobody at the machine.
    [Fact(Explicit = true)]
    public void A_window_going_full_screen_on_the_main_monitor_and_back_is_heard_both_ways()
    {
        var heard = new BlockingCollection<EdgeEvent>();
        using var strips = EdgeStrips.Start(e =>
        {
            if (e == EdgeEvent.FullScreen)
            {
                heard.Add(e);
            }
        });
        strips.HearsFullScreen = true;
        Thread.Sleep(200);
        var main = Monitors.At(0, 0).Bounds;
        var full = Window(main.X, main.Y, main.W, main.H);
        PInvoke.ShowWindow(full, SHOW_WINDOW_CMD.SW_SHOW);
        PInvoke.SetForegroundWindow(full);
        var opened = heard.TryTake(out _, 1000, TestContext.Current.CancellationToken);
        PInvoke.DestroyWindow(full);
        var closed = heard.TryTake(out _, 1000, TestContext.Current.CancellationToken);
        Assert.True(opened);
        Assert.True(closed);
    }

    static List<Rect> WorkAreas() => [.. Monitors.All().Select(m => Monitors.At(m.X, m.Y).Work)];

    /// <summary>Whether the shell has the window as an appbar: it takes no second registration.</summary>
    static bool Registered(HWND window)
    {
        var data = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>(), hWnd = window };
        if (PInvoke.SHAppBarMessage(PInvoke.ABM_NEW, ref data) == 0)
        {
            return true;
        }
        PInvoke.SHAppBarMessage(PInvoke.ABM_REMOVE, ref data);
        return false;
    }

    static HWND Window(int x, int y, int w, int h)
    {
        fixed (char* name = "STATIC")
        {
            return PInvoke.CreateWindowEx(0, name, null, WINDOW_STYLE.WS_POPUP, x, y, w, h, HWND.Null, HMENU.Null, HINSTANCE.Null, null);
        }
    }
}
