using Tack.Core.Geometry;
using Tack.Core.Reveal;

namespace Tack.Core.Tests.Reveal;

public class ViewTests
{
    static View Shown() => new() { Shown = true, Generation = 4, StayOpen = true, PeekUntil = TimeSpan.FromHours(1) };

    [Fact]
    public void A_tuck_clears_what_kept_the_board_open()
    {
        var view = Shown();
        view.Tip = new Rect(1, 2, 3, 4);
        view.Strip = new Rect(960, 0, 960, 2);
        view.EdgeArmed = true;
        view.SettingsHeld = true;
        view.Pressing = true;

        Assert.Equal(5UL, view.Tuck());
        Assert.False(view.Shown || view.StayOpen || view.EdgeArmed || view.SettingsHeld || view.Pressing);
        Assert.Null(view.PeekUntil);
        Assert.Null(view.Tip);
        Assert.Null(view.Strip);
        // Already tucked: nothing happens, and the generation holds still.
        Assert.Null(view.Tuck());
        Assert.Equal(5UL, view.Generation);
    }

    [Fact]
    public void Losing_the_keyboard_tucks_a_board_the_shortcut_brought_down_unless_visited_or_held()
    {
        Assert.True(Shown().LosingKeyboardTucks(clicking: false));

        var visited = Shown();
        visited.Visit();
        Assert.False(visited.LosingKeyboardTucks(false));
        Assert.False(new View { Shown = true }.LosingKeyboardTucks(false), "not held open: the pointer rules decide");
        var dragged = Shown();
        dragged.Dragging = "a";
        Assert.False(dragged.LosingKeyboardTucks(false));
        var menu = Shown();
        menu.MenuOpen = true;
        Assert.False(menu.LosingKeyboardTucks(false));
        var settings = Shown();
        settings.SettingsHeld = true;
        Assert.False(settings.LosingKeyboardTucks(false));
        var tucked = Shown();
        tucked.Tuck();
        Assert.False(tucked.LosingKeyboardTucks(false));
    }

    [Fact]
    public void Losing_the_keyboard_to_a_click_is_left_to_the_click_which_on_the_taskbar_tucks_nothing()
    {
        // The tray icon's press activates the taskbar: tucked now, its click would bring the board straight back.
        Assert.False(Shown().LosingKeyboardTucks(clicking: true));
        var (watch, view) = (new ShownWatch(), new View { Shown = true, Reason = RevealReason.Hotkey, StayOpen = true });
        Assert.Null(watch.TuckAt(view, TimeSpan.FromSeconds(1), (300, 900), clicked: false, TimeSpan.FromMilliseconds(250)));
        // Elsewhere, the click tucks it, as it would any board.
        Assert.Equal(TimeSpan.FromSeconds(1), watch.TuckAt(view, TimeSpan.FromSeconds(1), (300, 900), clicked: true, TimeSpan.FromMilliseconds(250)));
    }

    [Fact]
    public void Holding_a_board_that_is_down_only_sets_the_flag()
    {
        var view = Shown();

        Assert.False(view.HoldForSettings(true), "no reveal needed");
        Assert.True(view.SettingsHeld);
        // Nothing replays: still the same reveal, and the same again.
        Assert.False(view.HoldForSettings(true));
        Assert.True(view.Shown && view.StayOpen && view.Generation == 4);
    }

    [Fact]
    public void Holding_a_tucked_board_asks_for_a_reveal_once()
    {
        var view = new View();

        Assert.True(view.HoldForSettings(true));
        Assert.True(view.SettingsHeld);
        // The reveal came down: asking again (the focus event twice) is not another.
        view.Shown = true;
        Assert.False(view.HoldForSettings(true));
    }

    [Fact]
    public void Letting_go_ends_the_wait_for_a_visit_and_changes_nothing_else()
    {
        // The reveal and a peek stay as they were: the poller's rules decide.
        var view = Shown();
        view.HoldForSettings(true);

        Assert.False(view.HoldForSettings(false));
        Assert.False(view.SettingsHeld);
        Assert.False(view.StayOpen);
        Assert.True(view.Shown && view.PeekUntil.HasValue && view.Generation == 4);
    }

    [Fact]
    public void Letting_go_of_a_board_Settings_did_not_hold_changes_nothing()
    {
        var view = Shown();

        Assert.False(view.HoldForSettings(false));
        Assert.True(view.Shown && view.StayOpen && view.PeekUntil.HasValue && view.Generation == 4);
    }

    [Fact]
    public void A_tuck_while_held_ends_the_hold_until_the_focus_comes_back()
    {
        var view = Shown();
        view.HoldForSettings(true);

        view.Tuck();

        Assert.False(view.SettingsHeld);
        // Letting go afterwards does nothing; gaining the focus again holds and reveals.
        Assert.False(view.HoldForSettings(false));
        Assert.True(view.HoldForSettings(true) && view.SettingsHeld);
    }

    [Fact]
    public void The_board_rect_follows_the_window()
    {
        var view = new View { WindowPos = (100, 50), BoardRect = new Rect(10, 0, 20, 30) };

        var r = view.BoardOnScreen()!.Value;

        Assert.Equal(new Rect(110, 50, 20, 30), r);
        Assert.True(r.Contains(110, 50));
        Assert.False(r.Contains(130, 50));
        Assert.Equal(new Rect(108, 48, 24, 34), r.Inflate(2));
    }

    [Fact]
    public void The_tip_takes_clicks_like_the_board()
    {
        var view = new View { WindowPos = (100, 50), BoardRect = new Rect(10, 0, 20, 30) };
        Assert.False(view.Hit(115, 90));

        view.Tip = new Rect(12, 36, 10, 8);

        Assert.True(view.Hit(115, 90));
        Assert.False(view.Hit(111, 90), "between the tip's edge and the board's, the window lets clicks through");
    }

    [Fact]
    public void Rects_unite_intersect_and_convert_to_logical_pixels()
    {
        var a = new Rect(0, 0, 10, 10);
        var b = new Rect(5, -5, 10, 10);
        Assert.Equal(new Rect(0, -5, 15, 15), a.Union(b));
        Assert.Equal(new Rect(5, 0, 5, 5), a.Intersect(b));
        Assert.Null(a.Intersect(new Rect(10, 0, 5, 5)));
        // A snip at (1000, 600) physical on a 200% monitor whose window starts
        // at (0, 0), and on a 150% monitor to the right of it.
        Assert.Equal(new LogicalRect(500, 300, 200, 150), new Rect(1000, 600, 400, 300).ToLogical((0, 0), 2.0));
        var snip = new Rect(3000, 150, 300, 150);
        Assert.Equal(new LogicalRect(80, 100, 200, 100), snip.ToLogical((2880, 0), 1.5));
        Assert.Equal(120, snip.ToLogical((2880, 0), 1.0).X);
    }
}
