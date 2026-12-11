using Tack.Core.Pinboard.Motion;

namespace Tack.Core.Tests.Pinboard.Motion;

/// <summary>The row's glides and lifts: where each starts and where it ends.</summary>
public class RowMotionsTests
{
    const int Precision = 9;

    [Fact]
    public void A_glide_starts_where_the_slot_was_seen_and_ends_at_its_new_place()
    {
        // A slot moving from x 287 to x 218 starts 69 to the right of its new place.
        var from = RowMotions.Start(0, 287, 218);
        Assert.Equal(69, from);
        var glide = RowMotions.Glide(from, 452).Sample();
        Assert.Equal(452, glide.Duration);
        Assert.Equal([Channel.X], glide.Channels);
        Assert.Equal(69, glide.ValueAt(Channel.X, 0), Precision);
        Assert.Equal(0, glide.ValueAt(Channel.X, 1), Precision);
        Assert.Equal(0, glide.Underlying(Channel.X));
    }

    [Fact]
    public void A_glide_follows_the_layout_spring()
    {
        var glide = RowMotions.Glide(-100, 400).Sample();
        foreach (var t in new[] { 0.1, 0.3, 0.5, 0.8 })
        {
            Assert.Equal(-100 * (1 - Spring.Layout.Easing.At(t)), glide.ValueAt(Channel.X, t), 3);
            Assert.Equal(RowMotions.Left(-100, t * 400, 400), glide.ValueAt(Channel.X, t), 3);
        }
    }

    [Fact]
    public void What_is_left_of_a_glide_runs_from_its_start_to_nothing()
    {
        Assert.Equal(40, RowMotions.Left(40, 0, 300), Precision);
        Assert.Equal(40, RowMotions.Left(40, -5, 300), Precision);
        Assert.Equal(0, RowMotions.Left(40, 300, 300));
        Assert.Equal(0, RowMotions.Left(40, 900, 300));
        Assert.InRange(RowMotions.Left(40, 150, 300), 0, 40);
    }

    [Fact]
    public void A_retargeted_glide_starts_where_the_slot_is_seen_mid_glide()
    {
        // Halfway along a glide to x 100 from 40 to its right, the slot is seen at 100 + left; sent on to x 250, it starts there.
        var left = RowMotions.Left(40, 150, 300);
        var from = RowMotions.Start(left, 100, 250);
        Assert.Equal(100 + left, 250 + from, Precision);
    }

    [Fact]
    public void Only_a_print_travelling_further_than_a_step_past_its_width_lifts()
    {
        Assert.False(RowMotions.Lifts(120, 150));
        Assert.False(RowMotions.Lifts(120, -150));
        Assert.True(RowMotions.Lifts(120, 151));
        Assert.True(RowMotions.Lifts(120, -582));
    }

    [Fact]
    public void The_lift_rises_five_px_and_three_percent_at_its_crest_and_settles()
    {
        var lift = RowMotions.Lift(452).Sample();
        Assert.Equal(452, lift.Duration);
        Assert.Equal((0.0, 1.0), (lift.ValueAt(Channel.Y, 0), lift.ValueAt(Channel.Scale, 0)));
        // The crest is 45% of the eased way, which the frames reach to within a hair.
        Assert.Equal(-5, lift[Channel.Y].Min(), 1);
        Assert.Equal(1.03, lift[Channel.Scale].Max(), 2);
        Assert.True(lift[Channel.Y].Min() >= -5 && lift[Channel.Scale].Max() <= 1.03);
        Assert.Equal((0.0, 1.0), (lift.ValueAt(Channel.Y, 1), lift.ValueAt(Channel.Scale, 1)));
    }
}
