using Tack.Core.Pinboard.Motion;
using Tack.Core.Reveal;

namespace Tack.Core.Tests.Reveal;

public class LandingTests
{
    static readonly RevealSpeed[] All = [RevealSpeed.Instant, RevealSpeed.Normal, RevealSpeed.Slow];

    static MotionClock At(RevealSpeed speed)
    {
        var clock = new MotionClock();
        clock.SetScale(speed.MotionScale());
        return clock;
    }

    /// <summary>From the start of the reveal until the board goes up again by itself, ms.</summary>
    static double Down(RevealSpeed speed, TimeSpan landing) => (landing + speed.Stay() + speed.LeaveDelay()).TotalMilliseconds;

    [Fact]
    public void A_capture_that_flies_in_is_down_for_about_0_8_1_6_and_3_seconds()
    {
        Assert.Equal(800, Down(RevealSpeed.Instant, Landing.Flight(RevealSpeed.Instant)), 50.0);
        Assert.Equal(1600, Down(RevealSpeed.Normal, Landing.Flight(RevealSpeed.Normal)), 50.0);
        Assert.Equal(3000, Down(RevealSpeed.Slow, Landing.Flight(RevealSpeed.Slow)), 50.0);
    }

    [Fact]
    public void However_a_print_arrives_the_speeds_are_clearly_apart()
    {
        foreach (var landing in (Func<RevealSpeed, TimeSpan>[])[Landing.Flight, Landing.PinOn, Landing.Restore])
        {
            var (instant, normal, slow) = (Down(All[0], landing(All[0])), Down(All[1], landing(All[1])), Down(All[2], landing(All[2])));
            Assert.True(normal > 1.7 * instant && slow > 1.7 * normal, $"{instant} {normal} {slow}");
        }
    }

    [Fact]
    public void A_print_has_landed_only_when_every_part_of_its_motion_that_puts_it_there_is_over()
    {
        foreach (var speed in All)
        {
            var clock = At(speed);
            Assert.True(Landing.Flight(speed).TotalMilliseconds >= FlightTimes.At(clock).Total, $"{speed}");
            // Pinned on, it is pressed down by then, once the board is at rest.
            Assert.True(Landing.PinOn(speed).TotalMilliseconds >= clock.RestMs(reduced: false) + BoardMotions.PinOnDrop(clock, 1).Duration, $"{speed}");
            var (drop, pin) = (ClearMotions.RestoreDrop(clock), ClearMotions.RestorePin(clock));
            Assert.True(Landing.Restore(speed).TotalMilliseconds >= Math.Max(drop.Duration, pin.Delay + pin.Duration), $"{speed}");
            Assert.True(Landing.Board(speed) < Landing.PinOn(speed), $"{speed}");
        }
    }
}
