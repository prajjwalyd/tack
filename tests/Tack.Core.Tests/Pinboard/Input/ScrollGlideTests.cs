using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Motion;

namespace Tack.Core.Tests.Pinboard.Input;

/// <summary>
/// The scroll played by the compositor: the model moved on in one go, and its
/// approach as one eased motion, against the frame-by-frame model.
/// </summary>
public class ScrollGlideTests
{
    static ScrollModel Model(double max = 600)
    {
        var model = new ScrollModel(new MotionClock());
        model.SetExtent(max, glide: true);
        return model;
    }

    [Fact]
    public void Advancing_at_once_lands_where_the_frames_do()
    {
        var (stepped, advanced) = (Model(), Model());
        stepped.Wheel(new WheelTurn(100, true), revealed: true, reduced: false);
        advanced.Wheel(new WheelTurn(100, true), revealed: true, reduced: false);
        for (var i = 0; i < 10; i++)
        {
            stepped.Step(16);
        }
        advanced.Advance(160);
        Assert.Equal(stepped.Position, advanced.Position, 9);
    }

    [Fact]
    public void A_notch_settles_after_its_settle_time_and_not_before()
    {
        var model = Model();
        model.Wheel(new WheelTurn(100, true), revealed: true, reduced: false);
        var settle = model.SettleMs;
        // 95 ms times ln(100 / 0.25).
        Assert.Equal(95 * Math.Log(400), settle, 6);
        model.Advance(settle - 1);
        Assert.True(model.Moving);
        model.Advance(2);
        Assert.False(model.Moving);
        Assert.Equal(100, model.Position);
        Assert.Equal(0, model.SettleMs);
    }

    [Fact]
    public void A_notch_mid_glide_stacks_on_the_target_from_where_it_shows()
    {
        var model = Model();
        model.Wheel(new WheelTurn(100, true), revealed: true, reduced: false);
        model.Advance(95);
        var shown = model.Position;
        model.Wheel(new WheelTurn(100, true), revealed: true, reduced: false);
        Assert.Equal(shown, model.Position);
        Assert.Equal(200, model.Target);
    }

    [Fact]
    public void Edges_at_a_place_say_which_sides_have_more()
    {
        var model = Model(600);
        Assert.Equal(new ScrollEdges(false, true), model.EdgesAt(0));
        Assert.Equal(new ScrollEdges(true, true), model.EdgesAt(300));
        Assert.Equal(new ScrollEdges(true, false), model.EdgesAt(600));
        Assert.Equal(default, Model(0).EdgesAt(0));
    }

    [Fact]
    public void The_approach_easing_follows_the_model_and_ends_on_its_target()
    {
        var model = Model();
        model.Wheel(new WheelTurn(100, true), revealed: true, reduced: false);
        var (duration, tau) = (model.SettleMs, model.TauMs);
        var easing = new ApproachEasing(duration, tau);
        Assert.Equal(0, easing.At(0));
        Assert.Equal(1, easing.At(1));
        foreach (var share in new[] { 0.1, 0.3, 0.6, 0.9 })
        {
            var copy = Model();
            copy.Wheel(new WheelTurn(100, true), revealed: true, reduced: false);
            copy.Advance(share * duration);
            // Within the snap: the easing is stretched to end on the target where the model snaps.
            Assert.InRange(Math.Abs(copy.Position - 100 * easing.At(share)), 0, ScrollModel.SettlePx);
        }
    }
}
