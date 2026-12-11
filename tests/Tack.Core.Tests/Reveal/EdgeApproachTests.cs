using Tack.Core.Geometry;
using Tack.Core.Pinboard.Layout;
using Tack.Core.Reveal;

namespace Tack.Core.Tests.Reveal;

public class EdgeApproachTests
{
    [Fact]
    public void The_way_is_the_strips_width_from_the_windows_top_down_to_where_the_board_takes_the_pointer()
    {
        // A 2880 x 1800 panel at 200 %, its taskbar at the bottom: the window is the work area.
        var way = EdgeApproach.Of(new Rect(960, 0, 960, 2), (0, 0), (2880, 1704), 2.0);
        Assert.Equal(new Rect(960, 0, 960, RowLayout.BoardRect(1440, 0, 2.0).H), way);
    }

    [Fact]
    public void On_a_second_monitor_it_is_relative_to_that_monitors_window()
    {
        var way = EdgeApproach.Of(new Rect(3520, 336, 640, 2), (2880, 336), (1920, 1020), 1.0);
        Assert.Equal(new Rect(640, 0, 640, RowLayout.BoardRect(1920, 0, 1.0).H), way);
    }

    [Fact]
    public void A_strip_beside_the_window_gives_no_way_and_one_past_its_side_is_cut_to_it()
    {
        Assert.Null(EdgeApproach.Of(new Rect(3520, 336, 640, 2), (0, 0), (2880, 1704), 2.0));
        Assert.Equal(2880 - 2700, EdgeApproach.Of(new Rect(2700, 0, 400, 2), (0, 0), (2880, 1704), 2.0)?.W);
    }
}
