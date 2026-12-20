using Tack.Core.Edge;
using Tack.Core.Geometry;

namespace Tack.Core.Tests.Edge;

public class FullScreenMonitorsTests
{
    /// <summary>A laptop's screen, and a second monitor to its right, higher up.</summary>
    static readonly Rect s_laptop = new(0, 0, 2880, 1800);
    static readonly Rect s_second = new(2880, -336, 1920, 1080);
    static readonly Rect[] s_both = [s_laptop, s_second];

    static StackedWindow FullScreen(Rect monitor, bool topmost = false) => new(monitor, topmost, false, "Chrome_WidgetWin_1");

    static StackedWindow Window(Rect bounds, bool topmost = false) => new(bounds, topmost, true, "Notepad");

    static StackedWindow Desktop => new(s_laptop.Union(s_second), false, false, "Progman");

    [Fact]
    public void A_full_screen_app_counts_on_its_own_monitor_only_whichever_window_is_in_front_elsewhere()
    {
        // A video full screen on the second monitor, under a window on the laptop's that has the keyboard.
        var windows = new[] { Window(new Rect(100, 100, 1200, 900)), FullScreen(s_second), Desktop };
        Assert.Equal([s_second], FullScreenMonitors.Of(s_both, windows));
        // And full screen on both.
        Assert.Equal(s_both, FullScreenMonitors.Of(s_both, [FullScreen(s_laptop), FullScreen(s_second), Desktop]));
    }

    [Fact]
    public void A_window_in_front_of_it_on_the_same_monitor_takes_the_edge_back()
    {
        var windows = new[] { Window(new Rect(3000, 0, 800, 600)), FullScreen(s_second), Desktop };
        Assert.Empty(FullScreenMonitors.Of(s_both, windows));
    }

    [Fact]
    public void Topmost_windows_that_leave_some_of_the_monitor_uncovered_are_passed_over()
    {
        // The second monitor's taskbar, a notification and a picture-in-picture, over a video full screen there.
        var windows = new[]
        {
            new StackedWindow(s_second with { Y = 696, H = 48 }, true, false, "Shell_SecondaryTrayWnd"),
            Window(new Rect(4300, 300, 480, 270), topmost: true),
            FullScreen(s_second),
            Desktop,
        };
        Assert.Equal([s_second], FullScreenMonitors.Of(s_both, windows));
        // A topmost full-screen app counts as any other, and a topmost window over the whole monitor hides one under it.
        Assert.Equal([s_second], FullScreenMonitors.Of(s_both, [FullScreen(s_second, topmost: true), Desktop]));
        Assert.Empty(FullScreenMonitors.Of(s_both, [Window(s_second.Inflate(8), topmost: true), FullScreen(s_second), Desktop]));
    }

    [Fact]
    public void A_window_reaching_onto_a_monitor_by_a_few_pixels_is_in_front_there()
    {
        // Seen by its visible frame, a window maximised on the laptop's screen stays on it; a window dragged across does not.
        Assert.Equal([s_second], FullScreenMonitors.Of(s_both, [Window(s_laptop with { H = 1740 }), FullScreen(s_second), Desktop]));
        Assert.Empty(FullScreenMonitors.Of(s_both, [Window(new Rect(2000, 100, 1000, 700)), FullScreen(s_second), Desktop]));
    }

    [Fact]
    public void The_desktop_a_maximised_window_or_no_window_at_all_is_not_full_screen()
    {
        Assert.Empty(FullScreenMonitors.Of(s_both, [Desktop]));
        Assert.Empty(FullScreenMonitors.Of(s_both, [Window(s_second.Inflate(8)), Desktop]));
        Assert.Empty(FullScreenMonitors.Of(s_both, []));
    }
}
