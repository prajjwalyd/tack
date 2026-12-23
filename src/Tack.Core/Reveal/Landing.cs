using Tack.Core.Pinboard.Motion;

namespace Tack.Core.Reveal;

/// <summary>
/// How long what the board shows takes to land at a speed, from the moment it
/// is asked for: the motions' own lengths, so the stay after it
/// (<see cref="RevealSpeedTimes.Stay"/>) starts from what is seen. The board's
/// own delays are not in it: a cold reveal's devices or a picture still being
/// decoded land a print a little later, less motion a little sooner.
/// </summary>
public static class Landing
{
    /// <summary>The board alone: down, its swing over.</summary>
    public static TimeSpan Board(RevealSpeed speed) => Ms(Clock(speed).Scaled(Spring.Reveal.Ms));

    /// <summary>A capture flying in: the print has taken over from the flight.</summary>
    public static TimeSpan Flight(RevealSpeed speed) => Ms(FlightTimes.At(Clock(speed)).SettledAt);

    /// <summary>Any other new print: the board at rest, then the print pinned on.</summary>
    public static TimeSpan PinOn(RevealSpeed speed)
    {
        var clock = Clock(speed);
        return Ms(clock.RestMs(reduced: false) + clock.Scaled(BoardMotions.PinAtMs) + clock.Scaled(BoardMotions.ArrivedAfterMs));
    }

    /// <summary>Prints Undo brings back to a board that is down: they all drop at once, the last pin in.</summary>
    public static TimeSpan Restore(RevealSpeed speed)
    {
        var pin = ClearMotions.RestorePin(Clock(speed));
        return Ms(pin.Delay + pin.Duration);
    }

    static MotionClock Clock(RevealSpeed speed)
    {
        var clock = new MotionClock();
        clock.SetScale(speed.MotionScale());
        return clock;
    }

    static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);
}
