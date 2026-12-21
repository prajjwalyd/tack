using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Layout;

namespace Tack.Core.Tests.Pinboard.Input;

/// <summary>What the pointer is over on the composition board: the board, a print's slot, a button on a turned card.</summary>
public class BoardHitsTests
{
    const double StageX = 100;

    /// <summary>Three 160 by 100 prints: a 552 px row on a 552 px board, which fits.</summary>
    static readonly RowLayout Fits = new([new(160, 100, false), new(160, 100, false), new(160, 100, false)], 2000);

    /// <summary>Twelve of them in a 600 px window: a 520 px board that scrolls.</summary>
    static readonly RowLayout Scrolls = new([.. Enumerable.Range(0, 12).Select(_ => new RowEntry(160, 100, false))], 600);

    static (double X, double Y) Middle(RowLayout row, int index, double scroll = 0)
    {
        var (x, y) = BoardHits.SlotOrigin(row, StageX, scroll, index);
        return (x + row.Entries[index].Width / 2, y + row.Entries[index].Height / 2);
    }

    [Fact]
    public void Each_print_is_found_by_its_slot()
    {
        for (var i = 0; i < Fits.Count; i++)
        {
            var (x, y) = Middle(Fits, i);
            var hit = BoardHits.At(Fits, StageX, 0, x, y);
            Assert.Equal(HitPart.Print, hit.Part);
            Assert.Equal(i, hit.Index);
            Assert.Equal(80, hit.X, 6);
            Assert.Equal(50, hit.Y, 6);
        }
    }

    [Fact]
    public void Between_prints_and_in_the_lift_margin_is_the_felt()
    {
        var (left, _) = BoardHits.SlotOrigin(Fits, StageX, 0, 1);
        Assert.Equal(HitPart.Felt, BoardHits.At(Fits, StageX, 0, left - BoardMetrics.Gap / 2, 50).Part);
        Assert.Equal(HitPart.Felt, BoardHits.At(Fits, StageX, 0, StageX - 4, 50).Part);
        Assert.Equal(HitPart.Felt, BoardHits.At(Fits, StageX, 0, StageX + 200, BoardMetrics.BoardHeight + 4).Part);
    }

    [Fact]
    public void Past_the_lift_margin_is_outside_whatever_is_drawn_there()
    {
        Assert.Equal(HitPart.Outside, BoardHits.At(Fits, StageX, 0, StageX - BoardMetrics.Lift - 1, 50).Part);
        Assert.Equal(HitPart.Outside, BoardHits.At(Fits, StageX, 0, StageX + Fits.BoardWidth + BoardMetrics.Lift, 50).Part);
        Assert.Equal(HitPart.Outside, BoardHits.At(Fits, StageX, 0, StageX + 200, BoardMetrics.BoardHeight + BoardMetrics.Lift).Part);
        Assert.Equal(HitPart.Outside, BoardHits.At(Fits, StageX, 0, StageX + 200, -1).Part);
    }

    [Fact]
    public void Scrolling_moves_the_prints_under_a_still_pointer()
    {
        var (x, y) = Middle(Scrolls, 2);
        Assert.Equal(2, BoardHits.At(Scrolls, StageX, 0, x, y).Index);
        Assert.Equal(3, BoardHits.At(Scrolls, StageX, 178, x, y).Index);
    }

    [Fact]
    public void A_scrolling_row_is_cut_at_the_board_sides()
    {
        // Print 0 at scroll 100 starts left of the board: its part out there is not hit.
        var (left, _) = BoardHits.SlotOrigin(Scrolls, StageX, 100, 0);
        Assert.True(left < StageX);
        Assert.Equal(HitPart.Felt, BoardHits.At(Scrolls, StageX, 100, StageX - 2, 50).Part);
        Assert.Equal(0, BoardHits.At(Scrolls, StageX, 100, StageX + 2, 50).Index);
    }

    [Fact]
    public void Buttons_are_hit_only_on_the_print_that_shows_them()
    {
        var (left, top) = BoardHits.SlotOrigin(Fits, StageX, 0, 1);
        var keep = (X: left + BoardHits.ButtonInset + 9, Y: top + BoardHits.ButtonInset + 9);
        var unpin = (X: left + 160 - BoardHits.ButtonInset - 9, keep.Y);
        Assert.Equal(HitPart.Print, BoardHits.At(Fits, StageX, 0, keep.X, keep.Y).Part);
        Assert.Equal(HitPart.Keep, BoardHits.At(Fits, StageX, 0, keep.X, keep.Y, buttons: 1).Part);
        Assert.Equal(HitPart.Unpin, BoardHits.At(Fits, StageX, 0, unpin.X, unpin.Y, buttons: 1).Part);
        Assert.Equal(HitPart.Print, BoardHits.At(Fits, StageX, 0, left + 80, top + 50, buttons: 1).Part);
        Assert.Equal(HitPart.Print, BoardHits.At(Fits, StageX, 0, keep.X, keep.Y, buttons: 0).Part);
    }

    [Fact]
    public void A_button_rides_on_its_lifted_card()
    {
        // The card lifted 2 px: the button's top edge moved up with it.
        var top = BoardHits.ButtonInset - 1.5;
        Assert.Equal(HitPart.Outside, BoardHits.ButtonAt(160, 19, top, new CardPose(0, 0)));
        Assert.Equal(HitPart.Keep, BoardHits.ButtonAt(160, 19, top, new CardPose(0, -2)));
    }

    [Fact]
    public void A_button_turns_with_its_card_about_the_pin()
    {
        // Turned 10 degrees clockwise about (80, 7), the unpin button's centre moves down.
        var centre = (X: 160 - BoardHits.ButtonInset - 9, Y: BoardHits.ButtonInset + 9);
        var turn = 10 * Math.PI / 180;
        var (dx, dy) = (centre.X - 80, centre.Y - BoardMetrics.PinY);
        var turned = (X: 80 + dx * Math.Cos(turn) - dy * Math.Sin(turn), Y: BoardMetrics.PinY + dx * Math.Sin(turn) + dy * Math.Cos(turn));
        Assert.Equal(HitPart.Unpin, BoardHits.ButtonAt(160, turned.X, turned.Y, new CardPose(10, 0)));
        Assert.Equal(HitPart.Outside, BoardHits.ButtonAt(160, centre.X, centre.Y - 8, new CardPose(10, 0)));
    }
}
