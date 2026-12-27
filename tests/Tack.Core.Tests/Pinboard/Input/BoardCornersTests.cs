using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Input;
using Xunit;

namespace Tack.Core.Tests.Pinboard.Input;

/// <summary>The corner buttons: where they are, what of a corner is on them, and where a caption goes beside them.</summary>
public class BoardCornersTests
{
    const double StageX = 100;
    const double Width = 800;

    [Fact]
    public void They_fill_the_felts_corners_below_the_tallest_print()
    {
        var left = BoardCorners.Box(left: true, StageX, Width);
        var right = BoardCorners.Box(left: false, StageX, Width);
        Assert.Equal(StageX + BoardMetrics.FrameWidth, left.X);
        Assert.Equal(StageX + Width - BoardMetrics.FrameWidth, right.X + right.W);
        Assert.Equal(BoardMetrics.BoardHeight - BoardMetrics.FrameWidth, left.Y + left.H);
        // A print's corner is past the arc even hanging as low as one does.
        var (dx, dy) = (BoardMetrics.Pad - BoardMetrics.FrameWidth,
            left.Y + left.H - BoardMetrics.PrintTop - BoardMetrics.PhotoMaxHeight - 2 * BoardMetrics.PrintBorder);
        Assert.True(dx * dx + dy * dy > BoardCorners.Size * BoardCorners.Size);
    }

    [Theory]
    [InlineData(116, 134, true)]
    [InlineData(107, 121, true)]
    // The frame outside the corner, to its very edge.
    [InlineData(100, 149, true)]
    // The box's inner corner is past the arc.
    [InlineData(129, 121, false)]
    [InlineData(99, 140, false)]
    [InlineData(110, 150, false)]
    public void A_corner_is_a_quarter_circle_and_the_frame_around_it(double x, double y, bool on)
    {
        Assert.Equal(on, BoardCorners.On(left: true, StageX, Width, x, y));
        // The right corner is the same turned round, short of the board's far edge.
        Assert.Equal(on && x > StageX, BoardCorners.On(left: false, StageX, Width, 2 * StageX + Width - x, y));
    }

    [Theory]
    [InlineData(200, 50, 200)]
    [InlineData(110, 50, 134)]
    [InlineData(840, 50, 816)]
    // Too wide for both: it starts at the left.
    [InlineData(110, 900, 134)]
    public void A_caption_moves_aside_no_further_than_it_must(double x, double width, double at) =>
        Assert.Equal(at, BoardCorners.Beside(x, width, 134, 866));

    [Fact]
    public void A_caption_with_no_button_to_miss_stays() =>
        Assert.Equal(110, BoardCorners.Beside(110, 50, double.NegativeInfinity, double.PositiveInfinity));
}
