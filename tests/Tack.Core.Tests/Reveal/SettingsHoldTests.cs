using Tack.Core.Geometry;
using Tack.Core.Reveal;

namespace Tack.Core.Tests.Reveal;

/// <summary>Settings opened over a board that is down, and what keeps the board down once Settings lets go.</summary>
public class SettingsHoldTests
{
    static readonly TimeSpan s_t0 = TimeSpan.FromSeconds(100);
    static readonly TimeSpan s_delay = Ms(250);
    static readonly (int, int)? s_on = (1400, 200);
    static readonly (int, int)? s_off = (300, 900);

    static TimeSpan Ms(int n) => TimeSpan.FromMilliseconds(n);

    /// <summary>Brought down by the tray icon or the shortcut, the pointer not on it yet.</summary>
    static View Asked(RevealReason reason) => new() { Shown = true, Reason = reason, StayOpen = true, BoardRect = new Rect(1100, 0, 680, 400) };

    [Theory]
    [InlineData(RevealReason.Tray)]
    [InlineData(RevealReason.Hotkey)]
    public void Settings_closed_over_a_board_the_pointer_never_visited_sends_it_up_the_leave_delay_later(RevealReason reason)
    {
        var (watch, view) = (new ShownWatch(), Asked(reason));
        Assert.Null(watch.TuckAt(view, s_t0, s_off, clicked: false, s_delay));
        view.HoldForSettings(true);
        Assert.Null(watch.TuckAt(view, s_t0 + Ms(1000), s_off, false, s_delay));

        view.HoldForSettings(false);

        Assert.Equal(s_t0 + Ms(5000) + s_delay, watch.TuckAt(view, s_t0 + Ms(5000), s_off, false, s_delay));
        // Closing says it again, twice: the time stands.
        view.HoldForSettings(false);
        Assert.Equal(s_t0 + Ms(5000) + s_delay, watch.TuckAt(view, s_t0 + Ms(5010), s_off, false, s_delay));
        Assert.False(view.LosingKeyboardTucks(clicking: false), "the pointer rules decide now");
    }

    [Fact]
    public void A_press_on_the_taskbar_that_took_the_focus_from_Settings_keeps_the_board_down_for_the_tray_icon_to_toggle()
    {
        var (watch, view) = (new ShownWatch(), LetGo(_ => { }));
        // A slow click: held longer than the leave delay, and looked at again meanwhile.
        Assert.Equal(s_t0 + s_delay, watch.TuckAt(view, s_t0, s_off, false, s_delay, covered: true, pressingTaskbar: true));
        Assert.Equal(s_t0 + s_delay * 2, watch.TuckAt(view, s_t0 + s_delay, s_off, false, s_delay, covered: true, pressingTaskbar: true));
        // Let go of something else there: up the leave delay after the look that found it so.
        Assert.Equal(s_t0 + s_delay * 3, watch.TuckAt(view, s_t0 + s_delay * 2, s_off, false, s_delay, covered: true));
        Assert.Equal(s_t0 + s_delay * 3, watch.TuckAt(view, s_t0 + s_delay * 3, s_off, false, s_delay, covered: true));
        // A full-screen app still sends it up at once.
        (view.Reason, view.Fullscreen) = (RevealReason.Edge, true);
        Assert.Equal(s_t0, watch.TuckAt(view, s_t0, s_off, false, s_delay, covered: true, pressingTaskbar: true));
    }

    [Fact]
    public void Settings_going_when_it_held_nothing_leaves_a_board_asked_for_since_down()
    {
        // Settings lost the focus, the board went up and was asked for again; then Settings' window closes.
        var (watch, view) = (new ShownWatch(), Asked(RevealReason.Tray));
        view.HoldForSettings(true);
        view.HoldForSettings(false);
        view.Tuck();
        (view.Shown, view.StayOpen) = (true, true);

        view.HoldForSettings(false);

        Assert.Null(watch.TuckAt(view, s_t0, s_off, false, s_delay));
    }

    [Fact]
    public void Whatever_else_keeps_the_board_down_still_does_once_Settings_lets_go()
    {
        AssertKept(_ => { }, s_on);
        AssertKept(view => view.UndoOffered = true, s_off);
        AssertKept(view => view.MenuOpen = true, s_off);
        AssertKept(view => view.Dragging = "a", s_off);
        AssertKept(view => view.Pressing = true, s_off);

        // A peek runs to its end.
        var peeking = LetGo(view => view.PeekUntil = s_t0 + Ms(3000));
        Assert.Equal(s_t0 + Ms(3000) + s_delay, new ShownWatch().TuckAt(peeking, s_t0, s_off, false, s_delay));
    }

    static void AssertKept(Action<View> also, (int, int)? pointer) =>
        Assert.Null(new ShownWatch().TuckAt(LetGo(also), s_t0, pointer, false, s_delay));

    static View LetGo(Action<View> also)
    {
        var view = Asked(RevealReason.Tray);
        also(view);
        view.HoldForSettings(true);
        view.HoldForSettings(false);
        return view;
    }
}
