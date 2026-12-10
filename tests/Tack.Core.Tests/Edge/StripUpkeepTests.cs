using Tack.Core.Edge;
using Tack.Core.Geometry;

namespace Tack.Core.Tests.Edge;

public class StripUpkeepTests
{
    static readonly Rect s_left = new(960, 0, 960, 2);
    static readonly Rect s_right = new(3520, 336, 640, 2);
    static readonly HashSet<Rect> s_none = [];

    /// <summary>A strip still as it was made for <paramref name="zone"/>.</summary>
    static StripSeen Made(Rect zone) => new(zone, zone, zone, Visible: true, Topmost: true);

    [Fact]
    public void Strips_as_made_for_the_monitors_are_left_alone()
    {
        Assert.False(StripUpkeep.Lost([s_left, s_right], [Made(s_left), Made(s_right)], s_none));
        Assert.False(StripUpkeep.Lost([], [], s_none));
        // Rounded on a monitor of another DPI when made: where it came out is what counts.
        var rounded = Made(s_right) with { Placed = s_right with { W = 641 }, Now = s_right with { W = 641 } };
        Assert.False(StripUpkeep.Lost([s_right], [rounded], s_none));
    }

    [Fact]
    public void A_monitor_come_or_gone_makes_them_again()
    {
        Assert.True(StripUpkeep.Lost([s_left, s_right], [Made(s_left)], s_none));
        Assert.True(StripUpkeep.Lost([s_left], [Made(s_left), Made(s_right)], s_none));
        Assert.True(StripUpkeep.Lost([s_left, s_right with { X = 2880 }], [Made(s_left), Made(s_right)], s_none));
        // None could be made last time (no monitor, say): there are monitors now.
        Assert.True(StripUpkeep.Lost([s_left], [], s_none));
    }

    [Fact]
    public void A_strip_moved_hidden_dropped_from_the_topmost_band_or_gone_makes_them_again_though_the_zones_are_the_same()
    {
        var zones = new[] { s_left, s_right };
        Assert.True(StripUpkeep.Lost(zones, [Made(s_left), Made(s_right) with { Now = new Rect(-20000, -20000, 640, 2) }], s_none));
        Assert.True(StripUpkeep.Lost(zones, [Made(s_left) with { Visible = false }, Made(s_right)], s_none));
        Assert.True(StripUpkeep.Lost(zones, [Made(s_left), Made(s_right) with { Topmost = false }], s_none));
        Assert.True(StripUpkeep.Lost(zones, [Made(s_left) with { Now = null }, Made(s_right)], s_none));
    }

    [Fact]
    public void A_zone_whose_strip_could_not_be_made_is_not_looked_for_so_nothing_is_made_again_and_again()
    {
        HashSet<Rect> failed = [s_right];
        Assert.False(StripUpkeep.Lost([s_left, s_right], [Made(s_left)], failed));
        // Still, what was made is looked after.
        Assert.True(StripUpkeep.Lost([s_left, s_right], [Made(s_left) with { Visible = false }], failed));
        Assert.True(StripUpkeep.Lost([s_left, s_right], [], new HashSet<Rect> { s_right }));
    }

    [Theory]
    [InlineData(EdgeNotice.ForegroundChanged, false, true)]
    [InlineData(EdgeNotice.ForegroundChanged, true, false)]
    [InlineData(EdgeNotice.FullScreenChanged, false, true)]
    [InlineData(EdgeNotice.FullScreenChanged, true, false)]
    [InlineData(EdgeNotice.DisplaysChanged, false, false)]
    [InlineData(EdgeNotice.StripMoved, false, false)]
    [InlineData(EdgeNotice.SessionBack, false, false)]
    [InlineData(EdgeNotice.Resumed, false, false)]
    [InlineData(EdgeNotice.DisplayOn, false, false)]
    public void Only_a_window_come_to_the_front_or_a_full_screen_app_gone_raises_the_strips_and_never_over_a_full_screen_app(
        EdgeNotice notice, bool fullScreen, bool raises)
    {
        Assert.Equal(raises, StripUpkeep.Raises(notice, fullScreen));
    }
}
