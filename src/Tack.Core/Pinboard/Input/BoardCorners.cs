using Tack.Core.Geometry;

namespace Tack.Core.Pinboard.Input;

/// <summary>
/// The board's bottom corners, where its two corner buttons are: a quarter
/// circle about each corner of the felt, just under the lowest a print hangs.
/// Points are logical px on the window, y 0 at the screen edge.
/// </summary>
public static class BoardCorners
{
    /// <summary>From the felt's corner along each side.</summary>
    public const double Size = 24;

    /// <summary>Kept free between a corner button and a caption beside it.</summary>
    public const double CaptionGap = 4;

    const double FeltFoot = BoardMetrics.BoardHeight - BoardMetrics.FrameWidth;

    /// <summary>The buttons' top, on the window.</summary>
    public const double Top = FeltFoot - Size;

    /// <summary>The box around the left or right corner of a board <paramref name="width"/> wide, its left edge at <paramref name="stageX"/>.</summary>
    public static LogicalRect Box(bool left, double stageX, double width) => new(
        left ? stageX + BoardMetrics.FrameWidth : stageX + width - BoardMetrics.FrameWidth - Size, Top, Size, Size);

    /// <summary>Whether a point is on the corner's button. The frame outside it counts, so a pointer thrown into the corner is on it.</summary>
    public static bool On(bool left, double stageX, double width, double x, double y)
    {
        if (x < stageX || x >= stageX + width || y >= BoardMetrics.BoardHeight)
        {
            return false;
        }
        var across = left ? x - stageX : stageX + width - x;
        var dx = Math.Max(0, across - BoardMetrics.FrameWidth);
        var dy = Math.Max(0, FeltFoot - y);
        return dx * dx + dy * dy <= Size * Size;
    }

    /// <summary>
    /// Where a caption <paramref name="width"/> wide goes instead of
    /// <paramref name="x"/> to stay between <paramref name="from"/> and
    /// <paramref name="to"/>: moved no further than it must, and from the left
    /// if it is too wide for both.
    /// </summary>
    public static double Beside(double x, double width, double from, double to) => Math.Max(from, Math.Min(x, to - width));
}
