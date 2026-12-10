using Tack.Core.Edge;
using Tack.Core.Geometry;

namespace Tack.Core.Tests.Edge;

public class FullScreenWindowTests
{
    static readonly Rect s_monitor = new(2880, 336, 1920, 1080);

    [Fact]
    public void A_window_without_a_title_bar_over_the_whole_monitor_is_full_screen()
    {
        Assert.True(FullScreenWindow.Is(s_monitor, s_monitor, windowed: false, "Chrome_WidgetWin_1"));
        // A game's window may reach past the monitor's edges.
        Assert.True(FullScreenWindow.Is(s_monitor.Inflate(8), s_monitor, false, "UnityWndClass"));
    }

    [Fact]
    public void A_window_short_of_the_monitor_or_with_a_title_bar_is_not()
    {
        // Maximised above the taskbar.
        Assert.False(FullScreenWindow.Is(s_monitor with { H = 1020 }, s_monitor, false, "Chrome_WidgetWin_1"));
        // Maximised under a taskbar that hides itself: it covers the monitor, but is a window (titled or maximised).
        Assert.False(FullScreenWindow.Is(s_monitor.Inflate(8), s_monitor, true, "Notepad"));
        // On another monitor.
        Assert.False(FullScreenWindow.Is(new Rect(0, 0, 2880, 1800), s_monitor, false, "Chrome_WidgetWin_1"));
    }

    [Theory]
    [InlineData("Progman")]
    [InlineData("WorkerW")]
    [InlineData("Shell_TrayWnd")]
    [InlineData("Shell_SecondaryTrayWnd")]
    public void The_desktop_and_the_taskbars_are_never_full_screen_apps(string className)
    {
        Assert.False(FullScreenWindow.Is(s_monitor, s_monitor, false, className));
    }
}
