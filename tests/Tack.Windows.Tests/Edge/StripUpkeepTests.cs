using Tack.Core.Edge;
using Tack.Windows.Display;
using Tack.Windows.Edge;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Tests.Edge;

/// <summary>
/// The strips looking after themselves on what Windows says. Each test makes
/// real strips along the top of the monitors for a moment, and moves only its
/// own windows, off every screen.
/// </summary>
[Collection("EdgeStrips")]
public sealed unsafe class StripUpkeepTests
{
    [Fact]
    public void The_watch_hears_broadcasts_while_there_is_no_strip_at_all()
    {
        using var strips = Started();
        // Off: no strip, yet a top-level window of the thread's own is there for WM_DISPLAYCHANGE.
        Assert.Empty(OwnWindows.Of(StripThread.ClassName));
        Assert.Single(OwnWindows.Of(StripWatch.ClassName));
    }

    [Fact]
    public void A_strip_moved_or_hidden_behind_the_strips_back_is_made_again_where_it_belongs()
    {
        using var strips = Started(enabled: true);
        var first = OwnWindows.Of(StripThread.ClassName)[0];
        var zone = OwnWindows.Rect(first);
        // As Windows moves a window when the displays change: off every screen.
        PInvoke.SetWindowPos(first, HWND.Null, -20000, -20000, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
        Assert.True(OwnWindows.Until(() => OwnWindows.Of(StripThread.ClassName).Any(s => s != first && OwnWindows.Rect(s).Equals(zone))));
        Assert.DoesNotContain(first, OwnWindows.Of(StripThread.ClassName));

        var second = OwnWindows.Of(StripThread.ClassName)[0];
        PInvoke.ShowWindow(second, SHOW_WINDOW_CMD.SW_HIDE);
        Assert.True(OwnWindows.Until(() => OwnWindows.Of(StripThread.ClassName) is var now
            && !now.Contains(second) && now.Count == Monitors.All().Count && now.All(s => PInvoke.IsWindowVisible(s))));
    }

    [Fact]
    public void A_display_change_heard_by_the_watch_makes_again_a_strip_no_longer_topmost()
    {
        using var strips = Started(enabled: true);
        var first = HWND.Null;
        // A real window come to the front meanwhile puts the strip back on top,
        // or makes it again: lowered once more until it stays lowered.
        Assert.True(OwnWindows.Until(() =>
        {
            first = OwnWindows.Of(StripThread.ClassName).FirstOrDefault();
            // HWND_NOTOPMOST: only its z-order changes, which the strip itself does not look at.
            PInvoke.SetWindowPos(first, (HWND)(-2), 0, 0, 0, 0,
                SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE);
            Thread.Sleep(200);
            return OwnWindows.Of(StripThread.ClassName).Contains(first) && !ExStyle.Has(first, WINDOW_EX_STYLE.WS_EX_TOPMOST);
        }));

        PInvoke.PostMessage(OwnWindows.Of(StripWatch.ClassName)[0], PInvoke.WM_DISPLAYCHANGE, 0, 0);
        Assert.True(OwnWindows.Until(() => !OwnWindows.Of(StripThread.ClassName).Contains(first)));
        Assert.All(OwnWindows.Of(StripThread.ClassName), s => Assert.True(ExStyle.Has(s, WINDOW_EX_STYLE.WS_EX_TOPMOST)));
    }

    [Fact]
    public void Another_window_come_to_the_front_puts_the_strips_back_above_a_topmost_window_raised_since()
    {
        using var strips = Started(enabled: true);
        var cover = Cover();
        try
        {
            // A real window come to the front meanwhile raises the strips already: put the cover back over them.
            Assert.True(OwnWindows.Until(() =>
            {
                OnTop(cover);
                return Above(cover, OwnWindows.Of(StripThread.ClassName)[0]);
            }));
            PInvoke.PostMessage(OwnWindows.Of(StripWatch.ClassName)[0], PInvoke.WM_APP, (nuint)EdgeNotice.ForegroundChanged, 0);
            if (Monitors.FullScreenMonitor() is null)
            {
                Assert.True(OwnWindows.Until(() => Above(OwnWindows.Of(StripThread.ClassName)[0], cover)));
            }
        }
        finally
        {
            PInvoke.DestroyWindow(cover);
        }
    }

    // Explicit: a window of its own covers the last monitor for about a second
    // and takes the foreground, so it runs only when asked for
    // (dotnet test -- --explicit on), with nobody at the machine.
    [Fact(Explicit = true)]
    public void No_strip_is_left_over_a_full_screen_app_on_its_monitor_and_it_comes_back_after()
    {
        using var strips = Started(enabled: true);
        var monitor = Monitors.All()[^1];
        var zone = EdgeZone.Of(monitor, EdgeZone.Thickness);
        HWND full;
        fixed (char* name = "STATIC")
        {
            full = PInvoke.CreateWindowEx(0, name, null, WINDOW_STYLE.WS_POPUP | WINDOW_STYLE.WS_VISIBLE,
                monitor.X, monitor.Y, monitor.W, monitor.H, HWND.Null, HMENU.Null, HINSTANCE.Null, null);
        }
        try
        {
            PInvoke.SetForegroundWindow(full);
            // The hook skips this process's own windows, as it skips Tack's: told as the hook would tell it.
            Told(EdgeNotice.ForegroundChanged);
            Assert.True(OwnWindows.Until(() => !OwnWindows.Of(StripThread.ClassName).Any(s => At(s, zone))));
        }
        finally
        {
            PInvoke.DestroyWindow(full);
        }
        Told(EdgeNotice.ForegroundChanged);
        Assert.True(OwnWindows.Until(() => OwnWindows.Of(StripThread.ClassName).Any(s => At(s, zone))));
    }

    static void Told(EdgeNotice notice) => PInvoke.PostMessage(OwnWindows.Of(StripWatch.ClassName)[0], PInvoke.WM_APP, (nuint)notice, 0);

    static bool At(HWND strip, Core.Geometry.Rect zone) =>
        OwnWindows.Rect(strip) is var r && r.left == zone.X && r.top == zone.Y && r.right == zone.X + zone.W;

    static EdgeStrips Started(bool enabled = false)
    {
        var strips = EdgeStrips.Start(_ => { });
        strips.Enabled = enabled;
        Assert.True(OwnWindows.Until(() => OwnWindows.Of(StripThread.ClassName).Count == (enabled ? Monitors.All().Count : 0)));
        return strips;
    }

    /// <summary>A topmost window made after the strips, shown off every screen and never hit by the pointer.</summary>
    static HWND Cover()
    {
        HWND hwnd;
        fixed (char* name = "STATIC")
        {
            hwnd = PInvoke.CreateWindowEx(
                WINDOW_EX_STYLE.WS_EX_TOPMOST | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE
                    | WINDOW_EX_STYLE.WS_EX_LAYERED | WINDOW_EX_STYLE.WS_EX_TRANSPARENT,
                name, null, WINDOW_STYLE.WS_POPUP, -30000, -30000, 10, 10, HWND.Null, HMENU.Null, HINSTANCE.Null, null);
        }
        OnTop(hwnd);
        return hwnd;
    }

    static void OnTop(HWND hwnd) => PInvoke.SetWindowPos(hwnd, HWND.HWND_TOPMOST, 0, 0, 0, 0,
        SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW);

    /// <summary>Whether <paramref name="upper"/> lies above <paramref name="lower"/> in the z-order.</summary>
    static bool Above(HWND upper, HWND lower)
    {
        for (var w = PInvoke.GetWindow(lower, GET_WINDOW_CMD.GW_HWNDPREV); !w.IsNull; w = PInvoke.GetWindow(w, GET_WINDOW_CMD.GW_HWNDPREV))
        {
            if (w == upper)
            {
                return true;
            }
        }
        return false;
    }
}
