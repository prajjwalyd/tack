using Tack.Core.Reveal;

namespace Tack.Core.Tests.Reveal;

public class ShownWatchTests
{
    static readonly TimeSpan s_t0 = TimeSpan.FromSeconds(100);
    static readonly TimeSpan s_delay = Ms(250);

    static TimeSpan Ms(int n) => TimeSpan.FromMilliseconds(n);

    static View Down(RevealReason reason = RevealReason.Edge) => new() { Shown = true, Reason = reason };

    [Fact]
    public void The_pointer_off_the_board_tucks_it_the_leave_delay_later_and_on_it_keeps_it_down()
    {
        var (watch, view) = (new ShownWatch(), Down());
        Assert.Null(watch.TuckAt(view, s_t0, onBoard: true, clicked: false, s_delay));
        Assert.True(view.Entered);
        // Left: the time named is the next look; at it, the board goes.
        Assert.Equal(s_t0 + Ms(900) + s_delay, watch.TuckAt(view, s_t0 + Ms(900), false, false, s_delay));
        Assert.Equal(s_t0 + Ms(900) + s_delay, watch.TuckAt(view, s_t0 + Ms(1000), false, false, s_delay));
        Assert.True(watch.TuckAt(view, s_t0 + Ms(1150), false, false, s_delay) <= s_t0 + Ms(1150));
        // Back on it in time: nothing until it leaves again, and the delay starts over.
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(1100), true, false, s_delay));
        Assert.Equal(s_t0 + Ms(2000) + s_delay, watch.TuckAt(view, s_t0 + Ms(2000), false, false, s_delay));
    }

    [Fact]
    public void A_click_that_brought_another_window_forward_tucks_at_once_unless_something_holds_the_board()
    {
        var watch = new ShownWatch();
        Assert.Equal(s_t0, watch.TuckAt(new View { Shown = true, Reason = RevealReason.Hotkey, StayOpen = true }, s_t0, false, clicked: true, s_delay));
        Assert.Null(watch.TuckAt(new View { Shown = true, MenuOpen = true }, s_t0, false, true, s_delay));
        Assert.Null(watch.TuckAt(new View { Shown = true, Dragging = "a" }, s_t0, false, true, s_delay));
        // Settings is what holds the board down, though it lies outside it.
        Assert.Null(watch.TuckAt(new View { Shown = true, Reason = RevealReason.Settings, SettingsHeld = true }, s_t0, false, true, s_delay));
        // On the board, the click was the board's own.
        Assert.Null(watch.TuckAt(Down(), s_t0, true, true, s_delay));
    }

    [Fact]
    public void A_full_screen_app_tucks_at_once_but_not_under_a_drag_out_or_the_menu()
    {
        var watch = new ShownWatch();
        Assert.Equal(s_t0, watch.TuckAt(new View { Shown = true, Fullscreen = true }, s_t0, true, false, s_delay));
        Assert.Null(watch.TuckAt(new View { Shown = true, Fullscreen = true, Dragging = "a" }, s_t0, true, false, s_delay));
        Assert.Null(watch.TuckAt(new View { Shown = true, Fullscreen = true, MenuOpen = true }, s_t0, false, false, s_delay));
    }

    [Theory]
    [InlineData(RevealReason.Edge, false, false, true)]
    [InlineData(RevealReason.Edge, true, false, true)]
    [InlineData(RevealReason.New, false, false, true)]
    [InlineData(RevealReason.New, true, false, false)]
    [InlineData(RevealReason.Hotkey, false, false, false)]
    [InlineData(RevealReason.Tray, false, true, true)]
    [InlineData(RevealReason.Settings, true, true, false)]
    public void A_full_screen_app_tucks_the_edges_and_new_captures_board_and_beats_the_settings_hold(
        RevealReason reason, bool snipping, bool settingsHeld, bool tucks)
    {
        var view = Down(reason);
        view.Snipping = snipping;
        view.SettingsHeld = settingsHeld;
        Assert.False(ShownWatch.FullScreenTucks(view));
        view.Fullscreen = true;
        Assert.Equal(tucks, ShownWatch.FullScreenTucks(view));
    }

    [Fact]
    public void A_shortcut_or_tray_reveal_stays_until_the_pointer_has_been_on_the_board()
    {
        var (watch, view) = (new ShownWatch(), new View { Shown = true, Reason = RevealReason.Tray, StayOpen = true });
        Assert.Null(watch.TuckAt(view, s_t0, false, false, s_delay));
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(5000), true, false, s_delay));
        Assert.False(view.StayOpen);
        Assert.Equal(s_t0 + Ms(6000) + s_delay, watch.TuckAt(view, s_t0 + Ms(6000), false, false, s_delay));
    }

    [Fact]
    public void A_peek_keeps_the_board_down_to_its_end_unless_the_pointer_came_and_went()
    {
        var (watch, view) = (new ShownWatch(), new View { Shown = true, Reason = RevealReason.New, PeekUntil = s_t0 + Ms(3000) });
        Assert.Equal(s_t0 + Ms(3000) + s_delay, watch.TuckAt(view, s_t0, false, false, s_delay));
        Assert.True(watch.TuckAt(view, s_t0 + Ms(3250), false, false, s_delay) <= s_t0 + Ms(3250));

        (watch, view) = (new ShownWatch(), new View { Shown = true, Reason = RevealReason.New, PeekUntil = s_t0 + Ms(3000) });
        Assert.Equal(s_t0 + Ms(3000) + s_delay, watch.TuckAt(view, s_t0, false, false, s_delay));
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(500), true, false, s_delay));
        // Visited: leaving tucks it like any other reveal, the peek's end no longer counts.
        Assert.Equal(s_t0 + Ms(800) + s_delay, watch.TuckAt(view, s_t0 + Ms(800), false, false, s_delay));
    }

    [Fact]
    public void A_hold_letting_go_starts_the_leave_delay_from_then()
    {
        var (watch, view) = (new ShownWatch(), Down());
        Assert.Equal(s_t0 + s_delay, watch.TuckAt(view, s_t0, false, false, s_delay));
        view.MenuOpen = true;
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(100), false, false, s_delay));
        view.MenuOpen = false;
        Assert.Equal(s_t0 + Ms(4000) + s_delay, watch.TuckAt(view, s_t0 + Ms(4000), false, false, s_delay));
        view.SettingsHeld = true;
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(4100), false, false, s_delay));
        view.SettingsHeld = false;
        Assert.Equal(s_t0 + Ms(9000) + s_delay, watch.TuckAt(view, s_t0 + Ms(9000), false, false, s_delay));
        // A new reveal starts afresh.
        watch.Forget();
        Assert.Equal(s_t0 + Ms(9500) + s_delay, watch.TuckAt(view, s_t0 + Ms(9500), false, false, s_delay));
    }
}
