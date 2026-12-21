using Tack.Core.Pinboard.Layout;

namespace Tack.Core.Pinboard.Input;

/// <summary>
/// What is under a point on the board's window, as the XAML board's hit
/// testing finds it: the board and its <see cref="BoardMetrics.Lift"/> margin
/// take the pointer (as <see cref="RowLayout.BoardRect"/>), each print's whole
/// slot takes it (a steady box however its card leans), a row that overflows
/// is cut at the board's sides, and a hovered print's Keep and unpin buttons
/// take it where its turned and lifted card carries them. Points are logical
/// px on the window, y 0 at the screen edge.
/// </summary>
public static class BoardHits
{
    /// <summary>A print's round buttons, logical px.</summary>
    public const double ButtonSize = 18;

    /// <summary>From the card's top left to each button's box: the paper border and a little more.</summary>
    public const double ButtonInset = BoardMetrics.PrintBorder + 6;

    /// <summary>
    /// What is at (<paramref name="x"/>, <paramref name="y"/>) for the row
    /// <paramref name="row"/> on a board whose left edge is at <paramref name="stageX"/>,
    /// scrolled to <paramref name="scroll"/>. The print at <paramref name="buttons"/>
    /// (or none, -1) shows its buttons, its card at <paramref name="pose"/>.
    /// </summary>
    public static BoardHit At(RowLayout row, double stageX, double scroll, double x, double y, int buttons = -1, CardPose pose = default)
    {
        var width = row.BoardWidth;
        var lift = BoardMetrics.Lift;
        if (x < stageX - lift || x >= stageX + width + lift || y < 0 || y >= BoardMetrics.BoardHeight + lift)
        {
            return BoardHit.Outside;
        }
        // The rail is cut at the board's sides while the row scrolls: what lies past them is hidden.
        var inRail = row.Fits || (x >= stageX && x < stageX + width);
        if (!inRail)
        {
            return BoardHit.Felt;
        }
        if (buttons >= 0 && buttons < row.Count && Slot(row, stageX, scroll, buttons, x, y) is var (bx, by) && Inside(row, buttons, bx, by))
        {
            var entry = row.Entries[buttons];
            var part = ButtonAt(entry.Width, bx, by, pose);
            return new BoardHit(part == HitPart.Outside ? HitPart.Print : part, buttons, bx, by);
        }
        for (var i = row.Count - 1; i >= 0; i--)
        {
            var (sx, sy) = Slot(row, stageX, scroll, i, x, y);
            if (Inside(row, i, sx, sy))
            {
                return new BoardHit(HitPart.Print, i, sx, sy);
            }
        }
        return BoardHit.Felt;
    }

    /// <summary>
    /// Print <paramref name="index"/>'s slot on the window, logical px: its top
    /// left is the board's centre less the scroll, plus its place in the row.
    /// </summary>
    public static (double X, double Y) SlotOrigin(RowLayout row, double stageX, double scroll, int index) =>
        (stageX + row.BoardWidth / 2 - scroll + row.X[index], RowLayout.Y);

    /// <summary>
    /// Which button of a card <paramref name="w"/> wide is at (<paramref name="x"/>,
    /// <paramref name="y"/>) in its slot, with the card at <paramref name="pose"/>;
    /// <see cref="HitPart.Outside"/> for neither. The point is carried back
    /// through the card's lift and turn, so a button is hit where it is drawn.
    /// </summary>
    public static HitPart ButtonAt(double w, double x, double y, CardPose pose)
    {
        var (cx, cy) = (w / 2, BoardMetrics.PinY);
        var (dx, dy) = (x - cx, y - pose.LiftY - cy);
        var turn = -pose.Degrees * Math.PI / 180;
        var (px, py) = (cx + dx * Math.Cos(turn) - dy * Math.Sin(turn), cy + dx * Math.Sin(turn) + dy * Math.Cos(turn));
        if (py < ButtonInset || py > ButtonInset + ButtonSize)
        {
            return HitPart.Outside;
        }
        if (px >= ButtonInset && px <= ButtonInset + ButtonSize)
        {
            return HitPart.Keep;
        }
        var right = w - ButtonInset - ButtonSize;
        return px >= right && px <= right + ButtonSize ? HitPart.Unpin : HitPart.Outside;
    }

    static (double X, double Y) Slot(RowLayout row, double stageX, double scroll, int index, double x, double y)
    {
        var (left, top) = SlotOrigin(row, stageX, scroll, index);
        return (x - left, y - top);
    }

    static bool Inside(RowLayout row, int index, double x, double y)
    {
        var entry = row.Entries[index];
        return x >= 0 && y >= 0 && x < entry.Width && y < entry.Height;
    }
}
