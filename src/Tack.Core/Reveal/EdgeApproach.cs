using Tack.Core.Geometry;
using Tack.Core.Pinboard.Layout;

namespace Tack.Core.Reveal;

/// <summary>
/// The way from the edge to the board after an edge reveal: the strip of the
/// top edge the pointer rested on, its whole width, from the top of the window
/// down to the board's bottom and lift. Beside a board narrower than the
/// strip, the pointer may be still by the edge, or on its way down, without
/// being on the board. Until it reaches the board, the board's input window
/// takes the pointer here too, so Windows says when it leaves both, and the
/// board stays down as long as it is on either. Physical px.
/// </summary>
public static class EdgeApproach
{
    /// <summary>
    /// The way for a reveal from <paramref name="strip"/> (screen px) into a
    /// window at <paramref name="window"/>, <paramref name="size"/> big, on a
    /// monitor scaled by <paramref name="scale"/>: relative to the window, or
    /// null when the strip lies wholly beside it.
    /// </summary>
    public static Rect? Of(Rect strip, (int X, int Y) window, (int W, int H) size, double scale)
    {
        // As deep as where the window takes the pointer for the board, whatever its width.
        var depth = RowLayout.BoardRect(size.W / scale, 0, scale).H;
        return new Rect(strip.X - window.X, 0, strip.W, depth).Intersect(new Rect(0, 0, size.W, size.H));
    }
}
