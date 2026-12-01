namespace Tack.Core.Pinboard.Motion;

/// <summary>The return after Undo: a springy drop and the pins following it.</summary>
public static class ClearMotions
{
    public static Timeline RestoreDrop(MotionClock clock) =>
        new Timeline(clock.Scaled(420), fill: Fill.Forwards)
            .Key(0, new Pose { Opacity = 0, Y = -24, Scale = 0.98 }, CubicBezier.QuickOut)
            .Key(0.6, new Pose { Opacity = 1, Y = 3, Scale = 1.01 })
            .Key(0.8, new Pose { Opacity = 1, Y = -1, Scale = 1 })
            .Key(1, Pose.None with { Opacity = 1 });

    public static Timeline RestorePin(MotionClock clock) =>
        new Timeline(clock.Scaled(160), clock.Scaled(280), fill: Fill.Both)
            .Key(0, new Pose { Opacity = 0, Y = -4, Scale = 0.8 })
            .Key(1, Pose.None with { Opacity = 1 });
}
