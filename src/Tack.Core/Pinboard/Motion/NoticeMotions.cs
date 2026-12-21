namespace Tack.Core.Pinboard.Motion;

/// <summary>
/// A notice, a paper slip pinned under the board, as data at the clock's
/// speed: it eases in from a little higher and smaller and fades out, and
/// under reduced motion it only fades. The countdown line along its foot
/// shrinks over Undo's time, whatever the speed.
/// </summary>
public static class NoticeMotions
{
    const double InMs = 200;
    const double OutMs = 240;
    const double ReducedMs = 120;

    /// <summary>The slip coming in; a plain fade under reduced motion.</summary>
    public static Timeline In(MotionClock clock, bool reduced) => reduced
        ? BoardMotions.Fade(clock.Scaled(ReducedMs), 0, 1, CubicBezier.EaseOut, Fill.Forwards)
        : new Timeline(clock.Scaled(InMs), easing: CubicBezier.QuickOut, fill: Fill.Forwards)
            .Key(0, new Pose { Opacity = 0, Y = -4, Scale = 0.98 })
            .Key(1, Pose.None with { Opacity = 1 });

    /// <summary>The slip going: a fade, quicker under reduced motion.</summary>
    public static Timeline Out(MotionClock clock, bool reduced) =>
        BoardMotions.Fade(clock.Scaled(reduced ? ReducedMs : OutMs), 1, 0, CubicBezier.EaseIn, Fill.Forwards);

    /// <summary>The countdown line shrinking to its left end over <paramref name="ms"/>, independent of animation speed.</summary>
    public static Timeline Countdown(double ms) =>
        new Timeline(ms, fill: Fill.Forwards).Key(0, new Pose { ScaleX = 1 }).Key(1, new Pose { ScaleX = 0 });
}
