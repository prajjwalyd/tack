using Tack.Core.Geometry;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Access;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Layout;

namespace Tack.Core.Tests.Pinboard.Access;

/// <summary>Where screen readers are told the board's elements are: following the scroll and the screen's scale.</summary>
public class AccessBoundsTests
{
    const double StageX = 100;

    static readonly RowLayout Scrolls = new([.. Enumerable.Range(0, 12).Select(_ => new RowEntry(160, 100, false))], 600);

    [Fact]
    public void A_print_is_its_card_where_the_row_puts_it_and_follows_the_scroll()
    {
        var (x, y) = BoardHits.SlotOrigin(Scrolls, StageX, 0, 2);
        Assert.Equal(new LogicalRect(x, y, 160, 100), AccessBounds.Print(Scrolls, StageX, 0, 2));
        Assert.Equal(new LogicalRect(x - 50, y, 160, 100), AccessBounds.Print(Scrolls, StageX, 50, 2));
    }

    [Fact]
    public void The_buttons_sit_in_the_card_s_top_corners()
    {
        var card = new LogicalRect(10, 20, 160, 100);
        var keep = AccessBounds.Button(card, unpin: false);
        var unpin = AccessBounds.Button(card, unpin: true);
        Assert.Equal(new LogicalRect(10 + BoardHits.ButtonInset, 20 + BoardHits.ButtonInset, 18, 18), keep);
        Assert.Equal(10 + 160 - BoardHits.ButtonInset - 18, unpin.X);
        Assert.Equal(keep.Y, unpin.Y);
    }

    [Fact]
    public void The_list_is_the_whole_board_its_hidden_top_too()
    {
        Assert.Equal(new LogicalRect(StageX, -BoardMetrics.TopHidden, 520, BoardMetrics.ElementHeight), AccessBounds.Board(StageX, 520));
    }

    [Fact]
    public void Prints_scrolled_past_the_sides_are_off_screen()
    {
        Assert.False(AccessBounds.Offscreen(Scrolls, 0, 0));
        Assert.True(AccessBounds.Offscreen(Scrolls, 0, 11));
        Assert.False(AccessBounds.Offscreen(Scrolls, Scrolls.ScrollExtent, 11));
    }

    [Fact]
    public void On_screen_rects_are_physical_and_moved_with_the_window()
    {
        Assert.Equal(new Rect(1010, 5, 320, 200), AccessBounds.OnScreen(new LogicalRect(5, 2.5, 160, 100), (1000, 0), 2));
        Assert.Equal(new Rect(-24, -36, 240, 150), AccessBounds.OnScreen(new LogicalRect(-16, -24, 160, 100), (0, 0), 1.5));
    }
}
