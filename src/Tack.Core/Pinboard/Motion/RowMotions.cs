namespace Tack.Core.Pinboard.Motion;

/// <summary>
/// The row's own motions, as data, as the XAML board played them: a slot
/// gliding to its new place on the layout spring (its X from that place,
/// gliding to 0), and a print travelling further than a step along the row
/// lifting a little on the way. A print dragged along the row is held up at
/// the lift's height, and settles as it is let go.
/// </summary>
public static class RowMotions
{
    /// <summary>How much further than its own width a print must travel to lift.</summary>
    public const double LiftStep = 30;

    /// <summary>How far a lifted print rises, px (up), and how much bigger it grows.</summary>
    public const double LiftY = -5;

    public const double LiftScale = 1.03;

    /// <summary>The share of the lift's time it rises over; it settles over the rest.</summary>
    public const double LiftRise = 0.45;

    /// <summary>A slot's glide over <paramref name="ms"/>: from <paramref name="from"/> away from its new place to it.</summary>
    public static Timeline Glide(double from, double ms) =>
        new Timeline(ms)
            .Key(0, new Pose { X = from }, Spring.Layout.Easing)
            .Key(1, new Pose { X = 0 });

    /// <summary>How far from its place a slot is <paramref name="elapsedMs"/> into a glide from <paramref name="from"/> over <paramref name="ms"/>.</summary>
    public static double Left(double from, double elapsedMs, double ms)
    {
        var t = elapsedMs / ms;
        return t >= 1 ? 0 : from * (1 - Spring.Layout.Easing.At(Math.Max(0, t)));
    }

    /// <summary>
    /// Where a glide from <paramref name="fromX"/> to <paramref name="toX"/>
    /// starts, from its new place: still seen where it was, its old place
    /// plus <paramref name="left"/>, what was left of a glide there.
    /// </summary>
    public static double Start(double left, double fromX, double toX) => left + fromX - toX;

    /// <summary>Whether a print <paramref name="width"/> wide that moved <paramref name="dx"/> along the row lifts on the way.</summary>
    public static bool Lifts(double width, double dx) => Math.Abs(dx) > width + LiftStep;

    /// <summary>The lift over <paramref name="ms"/>, on the drop layer: up 5 px and 3% bigger at 45% of the way, settled as it arrives.</summary>
    public static Timeline Lift(double ms) =>
        new Timeline(ms, easing: CubicBezier.EaseInOut)
            .Key(0, Pose.None)
            .Key(LiftRise, new Pose { Y = LiftY, Scale = LiftScale })
            .Key(1, Pose.None);
}
