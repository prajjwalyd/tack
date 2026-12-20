using Tack.Core.Pinboard.Layout;

namespace Tack.Core.Pinboard.Input;

/// <summary>
/// Dragging a print along the row, as a pure rule. A press that moves past
/// <see cref="GestureMachine.DragPx"/> clearly sideways, within about 27° of
/// the row (<see cref="AlongRow"/>), moves the print along the row; any other
/// way, it drags the print's file out to another app at once, as it always
/// has, so a drag down into a chat, even a slanting one, starts just as
/// soon, and a wobbly start is a drag out rather than a move. Moving along the row, it
/// becomes that drag out the moment the pointer leaves the board, or goes
/// more than <see cref="AwayPx"/> above or below where it was pressed
/// (<see cref="Leaves"/>). Near the board's sides the row scrolls on
/// (<see cref="Edge"/>), and the print drops where its middle has got to,
/// within its group (<see cref="Target"/>). Points are logical px on the window.
/// </summary>
public static class RowDrags
{
    /// <summary>How far above or below where it was pressed the pointer goes before a move along the row becomes a drag out: half a photo's height.</summary>
    public const double AwayPx = 48;

    /// <summary>How near the board's sides the pointer scrolls the row on.</summary>
    public const double EdgePx = 48;

    /// <summary>How far the row scrolls on at a time while the pointer is near a side: a wide photo's width.</summary>
    public const double EdgeStepPx = 160;

    /// <summary>A press that moved (<paramref name="dx"/>, <paramref name="dy"/>) moves its print along the row, rather than dragging it out: over twice as far sideways as up or down.</summary>
    public static bool AlongRow(double dx, double dy) => Math.Abs(dx) > 2 * Math.Abs(dy);

    /// <summary>A move along the row with the pointer over <paramref name="hit"/>, <paramref name="dy"/> below where it was pressed, becomes a drag out.</summary>
    public static bool Leaves(BoardHit hit, double dy) => hit.Part == HitPart.Outside || Math.Abs(dy) > AwayPx;

    /// <summary>Which way the row scrolls on with the pointer at <paramref name="x"/>, on a board <paramref name="width"/> wide from <paramref name="left"/>: -1 back, 1 on, 0 neither.</summary>
    public static int Edge(double x, double left, double width) =>
        x < left + EdgePx ? -1 : x > left + width - EdgePx ? 1 : 0;

    /// <summary>
    /// Where print <paramref name="from"/> of <paramref name="row"/> drops with
    /// its left edge at <paramref name="left"/> (from the board's centre, as the
    /// row's places are): after every other print of its group, from
    /// <paramref name="first"/> to <paramref name="last"/>, whose middle its own middle has passed.
    /// </summary>
    public static int Target(RowLayout row, int from, double left, int first, int last)
    {
        var middle = left + row.Entries[from].Width / 2;
        var to = first;
        for (var i = first; i <= last; i++)
        {
            if (i != from && row.X[i] + row.Entries[i].Width / 2 < middle)
            {
                to++;
            }
        }
        return to;
    }

    /// <summary>Where print <paramref name="from"/>'s left edge may be carried: no further than its group, <paramref name="first"/> to <paramref name="last"/>, reaches.</summary>
    public static double Within(RowLayout row, int from, double left, int first, int last)
    {
        var start = row.X[first];
        var end = row.X[last] + row.Entries[last].Width - row.Entries[from].Width;
        return Math.Clamp(left, start, Math.Max(start, end));
    }
}
