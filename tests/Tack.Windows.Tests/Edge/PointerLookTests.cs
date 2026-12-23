using Tack.Core.Reveal;
using Tack.Core.Settings;
using Tack.Windows.Edge;

namespace Tack.Windows.Tests.Edge;

/// <summary>Looks at a board that is down with no strips, the pointer wherever it is: the board has no place, so the pointer is never on it.</summary>
public sealed class PointerLookTests
{
    [Fact]
    public void A_click_counts_as_the_strips_thread_saw_it_whatever_the_button_is_when_the_poller_looks()
    {
        // The tray's board, which stays down until the pointer has been on it: only a click outside tucks it now.
        var view = new View { Shown = true, Reason = RevealReason.Tray, StayOpen = true };
        var look = new PointerLook(new Lock(), view, () => new TackSettings(), () => false, strips: null);
        var now = EdgePoller.Now;

        look.Hear(EdgeEvent.Foreground, now);
        Assert.Equal(EdgeAction.None, look.Tick(now).Action);
        look.Hear(EdgeEvent.Clicked, now);
        Assert.Equal(EdgeAction.Tuck, look.Tick(now).Action);
    }

    [Fact]
    public void A_board_the_pointer_never_visited_goes_up_the_leave_delay_after_Settings_lets_go()
    {
        var view = new View { Shown = true, Reason = RevealReason.Tray, StayOpen = true };
        var look = new PointerLook(new Lock(), view, () => new TackSettings(), () => false, strips: null);
        var (now, delay) = (EdgePoller.Now, new TackSettings().Reveal.LeaveDelay());
        view.HoldForSettings(true);
        view.HoldForSettings(false);

        Assert.Equal(Decision.After(delay), look.Tick(now));
        Assert.Equal(EdgeAction.Tuck, look.Tick(now + delay).Action);
    }
}
