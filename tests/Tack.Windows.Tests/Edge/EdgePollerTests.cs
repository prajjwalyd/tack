using System.Diagnostics;
using Tack.Core.Geometry;
using Tack.Core.Reveal;
using Tack.Core.Settings;
using Tack.Windows.Edge;

namespace Tack.Windows.Tests.Edge;

// Its strips share a window class with EdgeStripsTests.
[Collection("EdgeStrips")]
public sealed class EdgePollerTests
{
    [Fact]
    public void A_tucked_board_with_edge_reveal_off_asks_for_nothing_and_stops_when_told()
    {
        var gate = new Lock();
        var settings = new TackSettings { EdgeReveal = false };
        var asked = 0;
        var poller = new EdgePoller(gate, new View(), () => settings, () => false);
        poller.RevealRequested += () => asked++;
        poller.TuckRequested += () => asked++;
        poller.Start();
        poller.Wake();
        poller.Dispose();
        // Told again after it stopped: nobody listens, and nothing breaks.
        poller.Wake();
        poller.Dispose();
        Assert.Equal(0, asked);
    }

    [Fact]
    public void A_board_down_with_the_pointer_off_it_waits_while_held_and_tucks_the_leave_delay_after_it_is_told_the_hold_let_go()
    {
        var gate = new Lock();
        var settings = new TackSettings();
        // Wherever the pointer is, it is not on a board off every screen.
        var view = new View { Shown = true, Reason = RevealReason.Hotkey, WindowPos = (-30000, -30000), BoardRect = new Rect(0, 0, 100, 100), MenuOpen = true };
        using var tucked = new ManualResetEventSlim();
        var poller = new EdgePoller(gate, view, () => settings, () => false);
        poller.TuckRequested += tucked.Set;
        poller.Start();
        try
        {
            Assert.False(tucked.Wait(TimeSpan.FromMilliseconds(600), TestContext.Current.CancellationToken));
            lock (gate)
            {
                view.MenuOpen = false;
            }
            var clock = Stopwatch.StartNew();
            poller.Wake();
            Assert.True(tucked.Wait(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken));
            Assert.InRange(clock.Elapsed, settings.Reveal.LeaveDelay() - TimeSpan.FromMilliseconds(20), TimeSpan.FromSeconds(1));
        }
        finally
        {
            poller.Dispose();
        }
    }
}
