using Tack.Core.Pinboard.Motion;

namespace Tack.Core.Reveal;

/// <summary>
/// Which preview a change made in Settings plays, and how long it keeps the
/// board down on its own. Only the two motion settings have one: the Slide
/// setting either way (the new way down is the point), and the flight turned
/// on (turned off, there is nothing to show). With Windows' animation effects
/// off the board moves one plain way whatever the settings, so nothing plays.
/// </summary>
public static class MotionPreviews
{
    /// <summary>
    /// Once the motion is over, how long the board holds still before the
    /// leave delay starts: about a second and a quarter in view with it.
    /// Class D: time to look at it, which a faster speed does not take away.
    /// </summary>
    public const double HoldMs = 1000;

    /// <summary>The Slide setting changed, either way.</summary>
    public static MotionPreview ForSlide(bool reduced) => reduced ? MotionPreview.None : MotionPreview.Reveal;

    /// <summary>The flight was turned on, or off.</summary>
    public static MotionPreview ForFlight(bool on, bool reduced) => on && !reduced ? MotionPreview.Flight : MotionPreview.None;

    /// <summary>
    /// How long <paramref name="preview"/> keeps the board down on its own at
    /// <paramref name="speed"/>, as a new print's peek does: the reveal's swing,
    /// or the flight until its card has landed, then the hold. None plays nothing, and keeps nothing down.
    /// </summary>
    public static TimeSpan Peek(MotionPreview preview, RevealSpeed speed)
    {
        if (preview == MotionPreview.None)
        {
            return TimeSpan.Zero;
        }
        var clock = new MotionClock();
        clock.SetScale(speed.MotionScale());
        var motion = preview == MotionPreview.Flight ? FlightTimes.At(clock).SettledAt : clock.Scaled(Spring.Reveal.Ms);
        return TimeSpan.FromMilliseconds(motion + MotionClock.Fixed(HoldMs, "time to look at it"));
    }
}
