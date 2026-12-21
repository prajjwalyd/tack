using Tack.Core.Geometry;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Layout;

namespace Tack.Core.Pinboard.Access;

/// <summary>
/// Where the board's screen-reader elements are, for a screen reader's
/// highlight and its "what is here": logical px on the board's window as the
/// row is laid out and scrolled now, and on the screen in physical px. The
/// list is the board element (its hidden top too, as the XAML board's); a
/// print is its card's box at rest, its buttons where its hover shows them;
/// a print scrolled past the board's sides is off screen.
/// </summary>
public static class AccessBounds
{
    /// <summary>The board, its hidden top included, for a board whose left edge is at <paramref name="stageX"/>.</summary>
    public static LogicalRect Board(double stageX, double width) =>
        new(stageX, -BoardMetrics.TopHidden, width, BoardMetrics.ElementHeight);

    /// <summary>Print <paramref name="index"/>'s card at rest, with the row at <paramref name="scroll"/>.</summary>
    public static LogicalRect Print(RowLayout row, double stageX, double scroll, int index)
    {
        var (x, y) = BoardHits.SlotOrigin(row, stageX, scroll, index);
        var entry = row.Entries[index];
        return new LogicalRect(x, y, entry.Width, entry.Height);
    }

    /// <summary>A print's Keep button (or, <paramref name="unpin"/>, its unpin button) on its card <paramref name="card"/>.</summary>
    public static LogicalRect Button(LogicalRect card, bool unpin)
    {
        var inset = BoardHits.ButtonInset;
        var x = unpin ? card.X + card.W - inset - BoardHits.ButtonSize : card.X + inset;
        return new LogicalRect(x, card.Y + inset, BoardHits.ButtonSize, BoardHits.ButtonSize);
    }

    /// <summary>Whether all of print <paramref name="index"/> is past the board's sides, where the rail hides it.</summary>
    public static bool Offscreen(RowLayout row, double scroll, int index) => !row.InView(index, scroll);

    /// <summary><paramref name="rect"/> on a window at <paramref name="origin"/> (physical px) drawn at <paramref name="scale"/>, in physical px on the screen.</summary>
    public static Rect OnScreen(LogicalRect rect, (int X, int Y) origin, double scale)
    {
        var left = HalfUp.Px(rect.X * scale);
        var top = HalfUp.Px(rect.Y * scale);
        var right = HalfUp.Px((rect.X + rect.W) * scale);
        var bottom = HalfUp.Px((rect.Y + rect.H) * scale);
        return new Rect(origin.X + left, origin.Y + top, right - left, bottom - top);
    }
}
