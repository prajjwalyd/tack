namespace Tack.Core.Pinboard.Motion;

/// <summary>
/// What Tack says on a paper slip, a notice or the one-time tip, as data at
/// the clock's speed: the slip slides out from under the board and back under
/// it, and under reduced motion it only fades. The countdown line along a
/// notice's foot shrinks over Undo's time, whatever the speed.
/// </summary>
public static class SlipMotions
{
    /// <summary>After a flight lands, when the tip shows; under reduced motion, after the plain pin-on.</summary>
    public const double TipDelayMs = 380;

    public const double ReducedTipDelayMs = 500;

    const double InMs = 260;
    const double OutMs = 200;
    const double ReducedMs = 120;

    /// <summary>A slip <paramref name="height"/> tall sliding out, all of it from behind the board; a plain fade under reduced motion.</summary>
    public static Timeline In(MotionClock clock, double height, bool reduced) => reduced
        ? BoardMotions.Fade(clock.Scaled(ReducedMs), 0, 1, CubicBezier.EaseOut, Fill.Forwards)
        : Slide(clock.Scaled(InMs), -height, 0, CubicBezier.QuickOut);

    /// <summary>The slip sliding back.</summary>
    public static Timeline Out(MotionClock clock, double height, bool reduced) => reduced
        ? BoardMotions.Fade(clock.Scaled(ReducedMs), 1, 0, CubicBezier.EaseIn, Fill.Forwards)
        : Slide(clock.Scaled(OutMs), 0, -height, CubicBezier.EaseIn);

    /// <summary>The countdown line shrinking to its left end over <paramref name="ms"/>, independent of animation speed.</summary>
    public static Timeline Countdown(double ms) =>
        new Timeline(ms, fill: Fill.Forwards).Key(0, new Pose { ScaleX = 1 }).Key(1, new Pose { ScaleX = 0 });

    static Timeline Slide(double ms, double from, double to, CubicBezier easing) =>
        new Timeline(ms, easing: easing, fill: Fill.Forwards).Key(0, new Pose { Y = from }).Key(1, new Pose { Y = to });
}
