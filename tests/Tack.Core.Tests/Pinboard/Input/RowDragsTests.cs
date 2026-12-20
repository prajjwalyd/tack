using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Layout;

namespace Tack.Core.Tests.Pinboard.Input;

/// <summary>Dragging a print along the row: which way a drag goes, when it leaves for another app, where the print drops, and where the row scrolls.</summary>
public class RowDragsTests
{
    /// <summary>Two kept prints 100 wide, then three 100, 40 and 160 wide, in a window wide enough for them all.</summary>
    static readonly RowLayout Row = new(
        [new(100, 80, true), new(100, 80, true), new(100, 80, false), new(40, 80, false), new(160, 80, false)], 2000);

    [Theory]
    [InlineData(5, 0, true)]
    [InlineData(-5, 2, true)]
    [InlineData(-5, 3, false)]
    [InlineData(4, 2, false)]
    [InlineData(3, 4, false)]
    [InlineData(0, -5, false)]
    public void A_drag_clearly_sideways_goes_along_the_row_and_any_other_way_out(double dx, double dy, bool along) =>
        Assert.Equal(along, RowDrags.AlongRow(dx, dy));

    [Fact]
    public void Along_the_row_it_leaves_for_another_app_off_the_board_or_well_above_or_below_the_press()
    {
        var print = new BoardHit(HitPart.Print, 2, 10, 10);

        Assert.False(RowDrags.Leaves(print, 0));
        Assert.False(RowDrags.Leaves(BoardHit.Felt, -RowDrags.AwayPx));
        Assert.True(RowDrags.Leaves(print, RowDrags.AwayPx + 1));
        Assert.True(RowDrags.Leaves(print, -RowDrags.AwayPx - 1));
        Assert.True(RowDrags.Leaves(BoardHit.Outside, 0));
    }

    [Fact]
    public void The_row_scrolls_back_near_the_left_side_and_on_near_the_right()
    {
        Assert.Equal(-1, RowDrags.Edge(100 + RowDrags.EdgePx - 1, 100, 500));
        Assert.Equal(0, RowDrags.Edge(100 + RowDrags.EdgePx, 100, 500));
        Assert.Equal(0, RowDrags.Edge(600 - RowDrags.EdgePx, 100, 500));
        Assert.Equal(1, RowDrags.Edge(600 - RowDrags.EdgePx + 1, 100, 500));
    }

    [Fact]
    public void A_print_drops_after_each_print_of_its_group_whose_middle_it_passed()
    {
        // The narrow print (3) carried right: past the middle of the wide one (4) it drops last.
        var wideMiddle = Row.X[4] + 80;
        Assert.Equal(3, RowDrags.Target(Row, 3, wideMiddle - 20 - 1, 2, 4));
        Assert.Equal(4, RowDrags.Target(Row, 3, wideMiddle - 20 + 1, 2, 4));
        // Carried left past the middle of the first unkept print, it drops first of the unkept.
        var firstMiddle = Row.X[2] + 50;
        Assert.Equal(2, RowDrags.Target(Row, 3, firstMiddle - 20 - 1, 2, 4));
        Assert.Equal(3, RowDrags.Target(Row, 3, Row.X[3], 2, 4));
    }

    [Fact]
    public void A_print_never_drops_outside_its_group()
    {
        // An unkept print carried all the way left stays after the kept ones.
        Assert.Equal(2, RowDrags.Target(Row, 4, Row.X[0] - 500, 2, 4));
        // A kept print carried far right stays among the kept.
        Assert.Equal(1, RowDrags.Target(Row, 0, Row.X[4] + 500, 0, 1));
    }

    [Fact]
    public void A_print_is_carried_no_further_than_its_group_reaches()
    {
        Assert.Equal(Row.X[2], RowDrags.Within(Row, 3, Row.X[0], 2, 4));
        Assert.Equal(Row.X[4] + 160 - 40, RowDrags.Within(Row, 3, 5000, 2, 4));
        Assert.Equal(Row.X[1], RowDrags.Within(Row, 0, 5000, 0, 1));
        Assert.Equal(Row.X[3] + 7, RowDrags.Within(Row, 3, Row.X[3] + 7, 2, 4));
    }
}
