using Tack.Core.Geometry;
using Tack.Core.Reveal;

namespace Tack.Core.Tests.Reveal;

public class ShownWatchTests
{
    static readonly TimeSpan s_t0 = TimeSpan.FromSeconds(100);
    static readonly TimeSpan s_delay = Ms(250);

    /// <summary>A narrow board in the middle of a window at the screen's top-left, and the way to it from a wider strip.</summary>
    static readonly Rect s_board = new(1100, 0, 680, 400);
    static readonly Rect s_approach = new(960, 0, 960, 400);
    static readonly (int, int)? s_on = (1400, 200);
    static readonly (int, int)? s_off = (300, 900);

    /// <summary>By the edge beside the board, where the pointer rested to reveal it.</summary>
    static readonly (int, int)? s_byTheEdge = (1000, 0);

    static TimeSpan Ms(int n) => TimeSpan.FromMilliseconds(n);

    static View Down(RevealReason reason = RevealReason.Edge) => new() { Shown = true, Reason = reason, BoardRect = s_board };

    [Fact]
    public void The_pointer_off_the_board_tucks_it_the_leave_delay_later_and_on_it_keeps_it_down()
    {
        var (watch, view) = (new ShownWatch(), Down());
        Assert.Null(watch.TuckAt(view, s_t0, s_on, clicked: false, s_delay));
        Assert.True(view.Entered);
        // Left: the time named is the next look; at it, the board goes.
        Assert.Equal(s_t0 + Ms(900) + s_delay, watch.TuckAt(view, s_t0 + Ms(900), s_off, false, s_delay));
        Assert.Equal(s_t0 + Ms(900) + s_delay, watch.TuckAt(view, s_t0 + Ms(1000), s_off, false, s_delay));
        Assert.True(watch.TuckAt(view, s_t0 + Ms(1150), s_off, false, s_delay) <= s_t0 + Ms(1150));
        // Back on it in time: nothing until it leaves again, and the delay starts over.
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(1100), s_on, false, s_delay));
        Assert.Equal(s_t0 + Ms(2000) + s_delay, watch.TuckAt(view, s_t0 + Ms(2000), s_off, false, s_delay));
    }

    [Fact]
    public void A_click_that_brought_another_window_forward_tucks_at_once_unless_something_holds_the_board()
    {
        var watch = new ShownWatch();
        Assert.Equal(s_t0, watch.TuckAt(new View { Shown = true, Reason = RevealReason.Hotkey, StayOpen = true }, s_t0, s_off, clicked: true, s_delay));
        Assert.Null(watch.TuckAt(new View { Shown = true, MenuOpen = true }, s_t0, s_off, true, s_delay));
        Assert.Null(watch.TuckAt(new View { Shown = true, Dragging = "a" }, s_t0, s_off, true, s_delay));
        // Settings is what holds the board down, though it lies outside it.
        Assert.Null(watch.TuckAt(new View { Shown = true, Reason = RevealReason.Settings, SettingsHeld = true }, s_t0, s_off, true, s_delay));
        // On the board, the click was the board's own.
        Assert.Null(watch.TuckAt(Down(), s_t0, s_on, true, s_delay));
    }

    [Fact]
    public void A_full_screen_app_tucks_at_once_but_not_under_a_drag_out_or_the_menu()
    {
        var watch = new ShownWatch();
        Assert.Equal(s_t0, watch.TuckAt(new View { Shown = true, Fullscreen = true, BoardRect = s_board }, s_t0, s_on, false, s_delay));
        Assert.Null(watch.TuckAt(new View { Shown = true, Fullscreen = true, Dragging = "a", BoardRect = s_board }, s_t0, s_on, false, s_delay));
        Assert.Null(watch.TuckAt(new View { Shown = true, Fullscreen = true, MenuOpen = true }, s_t0, s_off, false, s_delay));
    }

    [Fact]
    public void Gone_from_the_strip_above_the_board_window_before_the_look_it_named_or_onto_the_way_the_delay_runs_from_then()
    {
        var (watch, view) = (new ShownWatch(), Down());
        (view.Approach, view.Strip) = (s_approach with { Y = 48 }, new Rect(960, 0, 960, 2));
        (int, int) onStrip = (1300, 1);

        // Down the way and off it, said by the board's window before the look the strip named: from when it was said.
        Assert.Equal(s_t0 + s_delay, watch.TuckAt(view, s_t0, onStrip, false, s_delay, covered: true));
        Assert.Equal(s_t0 + Ms(100) + s_delay, watch.TuckAt(view, s_t0 + Ms(100), s_off, false, s_delay, covered: true));
        // On the way at the look the strip named, under no window of the app's (not shown yet): from now, as anywhere it does not say.
        watch.Forget();
        Assert.Equal(s_t0 + s_delay, watch.TuckAt(view, s_t0, onStrip, false, s_delay, covered: true));
        Assert.Equal(s_t0 + s_delay * 2, watch.TuckAt(view, s_t0 + s_delay, (1000, 300), false, s_delay, covered: true));
    }

    [Fact]
    public void A_press_on_the_board_keeps_it_down_through_any_look_until_it_lets_go()
    {
        var (watch, view) = (new ShownWatch(), Down());
        Assert.Null(watch.TuckAt(view, s_t0, s_on, false, s_delay));
        view.Pressing = true;
        // Carried off the board with the button held, while something else has the poller look: a click or a full-screen app too.
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(100), s_off, false, s_delay, covered: true));
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(5000), s_off, clicked: true, s_delay, covered: true));
        view.Fullscreen = true;
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(5100), s_off, false, s_delay, covered: true));
        (view.Fullscreen, view.Pressing) = (false, false);
        // Let go off the board: the leave delay from then.
        Assert.Equal(s_t0 + Ms(6000) + s_delay, watch.TuckAt(view, s_t0 + Ms(6000), s_off, false, s_delay, covered: true));
    }

    [Fact]
    public void Undo_after_a_clear_keeps_the_board_down_wherever_the_pointer_goes_until_it_is_gone()
    {
        var (watch, view) = (new ShownWatch(), Down());
        Assert.Null(watch.TuckAt(view, s_t0, s_on, false, s_delay));
        view.UndoOffered = true;
        // Off the board, under another window, for as long as Undo is offered.
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(100), s_off, false, s_delay));
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(4000), s_off, false, s_delay, covered: true));
        view.UndoOffered = false;
        // Gone with the pointer off the board: the leave delay from then.
        Assert.Equal(s_t0 + Ms(5000) + s_delay, watch.TuckAt(view, s_t0 + Ms(5000), s_off, false, s_delay));
        // Gone with the pointer on it: it stays down until the pointer leaves.
        view.UndoOffered = true;
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(6000), s_on, false, s_delay));
        view.UndoOffered = false;
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(11000), s_on, false, s_delay));
    }

    [Fact]
    public void Undo_does_not_hold_the_board_against_a_click_elsewhere_a_full_screen_app_or_a_tuck()
    {
        var view = Down();
        view.UndoOffered = true;
        Assert.Equal(s_t0, new ShownWatch().TuckAt(view, s_t0, s_off, clicked: true, s_delay));
        view.Fullscreen = true;
        Assert.Equal(s_t0, new ShownWatch().TuckAt(view, s_t0, s_off, false, s_delay));
        view.Tuck();
        Assert.False(view.UndoOffered);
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
        var (watch, view) = (new ShownWatch(), new View { Shown = true, Reason = RevealReason.Tray, StayOpen = true, BoardRect = s_board });
        Assert.Null(watch.TuckAt(view, s_t0, s_off, false, s_delay));
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(5000), s_on, false, s_delay));
        Assert.False(view.StayOpen);
        Assert.Equal(s_t0 + Ms(6000) + s_delay, watch.TuckAt(view, s_t0 + Ms(6000), s_off, false, s_delay));
    }

    [Fact]
    public void A_peek_keeps_the_board_down_to_its_end_unless_the_pointer_came_and_went()
    {
        var (watch, view) = (new ShownWatch(), new View { Shown = true, Reason = RevealReason.New, PeekUntil = s_t0 + Ms(3000), BoardRect = s_board });
        Assert.Equal(s_t0 + Ms(3000) + s_delay, watch.TuckAt(view, s_t0, s_off, false, s_delay));
        Assert.True(watch.TuckAt(view, s_t0 + Ms(3250), s_off, false, s_delay) <= s_t0 + Ms(3250));

        (watch, view) = (new ShownWatch(), new View { Shown = true, Reason = RevealReason.New, PeekUntil = s_t0 + Ms(3000), BoardRect = s_board });
        Assert.Equal(s_t0 + Ms(3000) + s_delay, watch.TuckAt(view, s_t0, s_off, false, s_delay));
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(500), s_on, false, s_delay));
        // Visited: leaving tucks it like any other reveal, the peek's end no longer counts.
        Assert.Equal(s_t0 + Ms(800) + s_delay, watch.TuckAt(view, s_t0 + Ms(800), s_off, false, s_delay));
    }

    [Fact]
    public void Prints_arriving_on_a_board_visited_before_are_seen_and_a_visit_after_them_counts_again()
    {
        var (watch, view) = (new ShownWatch(), Down());
        Assert.Null(watch.TuckAt(view, s_t0, s_on, false, s_delay));
        // Off it, about to go up: then prints come (a new one, or Undo's).
        Assert.Equal(s_t0 + Ms(100) + s_delay, watch.TuckAt(view, s_t0 + Ms(100), s_off, false, s_delay));
        view.Peek(s_t0 + Ms(2000));
        Assert.Equal(s_t0 + Ms(2000) + s_delay, watch.TuckAt(view, s_t0 + Ms(150), s_off, false, s_delay));
        // A shorter peek never cuts it short, and a click elsewhere still sends the board up at once.
        view.Peek(s_t0 + Ms(1000));
        Assert.Equal(s_t0 + Ms(2000) + s_delay, watch.TuckAt(view, s_t0 + Ms(200), s_off, false, s_delay));
        Assert.Equal(s_t0 + Ms(250), watch.TuckAt(view, s_t0 + Ms(250), s_off, clicked: true, s_delay));
        // Onto the board and off again: it leaves as after any visit.
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(300), s_on, false, s_delay));
        Assert.Equal(s_t0 + Ms(400) + s_delay, watch.TuckAt(view, s_t0 + Ms(400), s_off, false, s_delay));
    }

    [Fact]
    public void Fresh_from_the_edge_the_way_to_the_board_keeps_it_down_until_the_pointer_reaches_the_board()
    {
        var (watch, view) = (new ShownWatch(), Down());
        view.Approach = s_approach;
        // Still by the edge beside a narrow board, for as long as it likes.
        Assert.Null(watch.TuckAt(view, s_t0, s_byTheEdge, false, s_delay));
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(60000), (1000, 380), false, s_delay));
        Assert.False(view.Entered);
        // Off the way and the board: the leave delay, as off the board.
        Assert.Equal(s_t0 + Ms(61000) + s_delay, watch.TuckAt(view, s_t0 + Ms(61000), s_off, false, s_delay));
        // Back on it in time, then onto the board: the way is gone, the board alone counts.
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(61100), s_byTheEdge, false, s_delay));
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(62000), s_on, false, s_delay));
        Assert.True(view.Entered);
        Assert.Null(view.Approach);
        Assert.Equal(s_t0 + Ms(63000) + s_delay, watch.TuckAt(view, s_t0 + Ms(63000), s_byTheEdge, false, s_delay));
    }

    [Fact]
    public void A_visit_the_board_told_of_counts_though_no_look_saw_the_pointer_there()
    {
        // The shortcut's board: the pointer came onto it and left before anything looked.
        var (watch, view) = (new ShownWatch(), Down(RevealReason.Hotkey));
        view.StayOpen = true;
        view.Approach = s_approach;
        view.Visit();
        Assert.Null(view.Approach);
        Assert.Equal(s_t0 + s_delay, watch.TuckAt(view, s_t0, s_off, false, s_delay));
    }

    [Fact]
    public void The_way_from_the_edge_ends_with_the_tuck()
    {
        var view = Down();
        view.Approach = s_approach;
        view.Tuck();
        Assert.Null(view.Approach);
        Assert.False(view.OnApproach(1000, 0));
    }

    [Fact]
    public void A_pointer_that_cannot_be_read_counts_as_off_the_board_and_the_way()
    {
        var (watch, view) = (new ShownWatch(), Down());
        view.Approach = s_approach;
        Assert.Equal(s_t0 + s_delay, watch.TuckAt(view, s_t0, null, false, s_delay));
    }

    [Fact]
    public void A_hold_letting_go_starts_the_leave_delay_from_then()
    {
        var (watch, view) = (new ShownWatch(), Down());
        Assert.Equal(s_t0 + s_delay, watch.TuckAt(view, s_t0, s_off, false, s_delay));
        view.MenuOpen = true;
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(100), s_off, false, s_delay));
        view.MenuOpen = false;
        Assert.Equal(s_t0 + Ms(4000) + s_delay, watch.TuckAt(view, s_t0 + Ms(4000), s_off, false, s_delay));
        view.SettingsHeld = true;
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(4100), s_off, false, s_delay));
        view.SettingsHeld = false;
        Assert.Equal(s_t0 + Ms(9000) + s_delay, watch.TuckAt(view, s_t0 + Ms(9000), s_off, false, s_delay));
        // A new reveal starts afresh.
        watch.Forget();
        Assert.Equal(s_t0 + Ms(9500) + s_delay, watch.TuckAt(view, s_t0 + Ms(9500), s_off, false, s_delay));
    }

    [Fact]
    public void A_window_over_the_board_takes_the_pointer_off_it_whatever_the_coordinates_say()
    {
        var (watch, view) = (new ShownWatch(), Down());

        Assert.Equal(s_t0 + s_delay, watch.TuckAt(view, s_t0, s_on, false, s_delay, covered: true));
        Assert.False(view.Entered, "not visited: the pointer is on the window over the board");
        // Out from under it before the delay is up, on the board: kept down, with nothing to look at until the board says the pointer left.
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(100), s_on, false, s_delay));
        Assert.True(view.Entered);
        // Under it again, until the delay is up.
        Assert.Equal(s_t0 + Ms(200) + s_delay, watch.TuckAt(view, s_t0 + Ms(200), s_on, false, s_delay, covered: true));
        Assert.True(watch.TuckAt(view, s_t0 + Ms(200) + s_delay, s_on, false, s_delay, covered: true) <= s_t0 + Ms(200) + s_delay);
    }

    [Fact]
    public void The_way_from_the_edge_counts_only_while_the_board_window_is_under_the_pointer()
    {
        var (watch, view) = (new ShownWatch(), Down());
        view.Approach = s_approach;

        Assert.Null(watch.TuckAt(view, s_t0, s_byTheEdge, false, s_delay));
        // The board's window is not shown yet, or another is over the way: it goes up unless that changes.
        Assert.Equal(s_t0 + Ms(100) + s_delay, watch.TuckAt(view, s_t0 + Ms(100), s_byTheEdge, false, s_delay, covered: true));
    }

    [Fact]
    public void Under_a_taskbar_docked_at_the_top_the_strip_above_the_board_window_counts_as_on_the_way()
    {
        var (watch, view) = (new ShownWatch(), Down());
        // The window starts under the taskbar, so the way does not reach the strip at the top of the monitor.
        (view.Approach, view.Strip) = (s_approach with { Y = 48 }, new Rect(960, 0, 960, 2));
        (int, int) onStrip = (1300, 1);

        // On the taskbar there, under no window of the app's: kept down, looked at again.
        Assert.Equal(s_t0 + s_delay, watch.TuckAt(view, s_t0, onStrip, false, s_delay, covered: true));
        Assert.Equal(s_t0 + s_delay * 2, watch.TuckAt(view, s_t0 + s_delay, onStrip, false, s_delay, covered: true));
        // Gone along the taskbar by the look it named: it left after it was last seen there, so up at once, not a whole delay more.
        Assert.Equal(s_t0 + s_delay * 2, watch.TuckAt(view, s_t0 + s_delay * 2, (300, 1), false, s_delay, covered: true));
        // A visit ends it, as it ends the way.
        view.Visit();
        Assert.Null(view.Strip);
        Assert.False(view.OnStrip(1300, 1));
    }
}
