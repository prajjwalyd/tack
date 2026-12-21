using Tack.Core.Pinboard.Life;

namespace Tack.Core.Tests.Pinboard.Life;

/// <summary>The composition board's life: frame first, shown, folding, grace, released, and a lost device.</summary>
public class BoardLifeTests
{
    const LifeEffects Cold = LifeEffects.MakeFrame | LifeEffects.MakeDevices | LifeEffects.Show | LifeEffects.Open;

    [Fact]
    public void A_new_board_has_nothing_made()
    {
        var life = new BoardLife();
        Assert.Equal(LifeState.Cold, life.State);
        Assert.False(life.HasDevices);
        Assert.False(life.OnScreen);
    }

    [Fact]
    public void A_cold_reveal_comes_down_frame_first_and_makes_the_devices_on_a_worker()
    {
        var life = new BoardLife();
        Assert.Equal(Cold, life.Reveal());
        Assert.Equal(LifeState.FrameFirst, life.State);
        Assert.True(life.OnScreen);
        Assert.False(life.HasDevices);
    }

    [Fact]
    public void The_prints_are_drawn_once_the_devices_are_ready()
    {
        var life = new BoardLife();
        life.Reveal();
        Assert.Equal(LifeEffects.DrawPrints, life.DevicesReady(life.Generation));
        Assert.Equal(LifeState.Shown, life.State);
        Assert.True(life.HasDevices);
    }

    [Fact]
    public void A_reveal_while_down_does_nothing()
    {
        var life = Shown();
        Assert.Equal(LifeEffects.None, life.Reveal());
        Assert.Equal(LifeState.Shown, life.State);
    }

    [Fact]
    public void A_tuck_folds_then_hides_and_starts_the_grace_period()
    {
        var life = Shown();
        Assert.Equal(LifeEffects.Fold, life.Tuck());
        Assert.Equal(LifeState.Folding, life.State);
        Assert.Equal(LifeEffects.Hide | LifeEffects.StartGrace, life.Folded());
        Assert.Equal(LifeState.Grace, life.State);
        Assert.False(life.OnScreen);
        Assert.True(life.HasDevices);
    }

    [Fact]
    public void A_reveal_in_grace_is_warm_with_nothing_made()
    {
        var life = InGrace();
        Assert.Equal(LifeEffects.StopGrace | LifeEffects.Show | LifeEffects.Open, life.Reveal());
        Assert.Equal(LifeState.Shown, life.State);
    }

    [Fact]
    public void A_reveal_while_folding_turns_straight_back()
    {
        var life = Shown();
        life.Tuck();
        Assert.Equal(LifeEffects.Open, life.Reveal());
        Assert.Equal(LifeState.Shown, life.State);
        Assert.Equal(LifeEffects.None, life.Folded());
    }

    [Fact]
    public void The_grace_period_ending_releases_everything_and_the_next_reveal_is_cold()
    {
        var life = InGrace();
        Assert.Equal(LifeEffects.Release, life.GraceOver());
        Assert.Equal(LifeState.Cold, life.State);
        Assert.False(life.HasDevices);
        Assert.Equal(Cold, life.Reveal());
    }

    [Fact]
    public void The_grace_period_ending_after_a_reveal_changes_nothing()
    {
        var life = InGrace();
        life.Reveal();
        Assert.Equal(LifeEffects.None, life.GraceOver());
        Assert.Equal(LifeState.Shown, life.State);
    }

    [Fact]
    public void The_grace_period_is_three_minutes() => Assert.Equal(TimeSpan.FromMinutes(3), BoardLife.Grace);

    [Fact]
    public void Tucked_before_the_devices_are_ready_the_prints_are_drawn_anyway_and_the_next_reveal_is_warm()
    {
        var life = new BoardLife();
        life.Reveal();
        var generation = life.Generation;
        life.Tuck();
        life.Folded();
        Assert.Equal(LifeEffects.DrawPrints, life.DevicesReady(generation));
        Assert.Equal(LifeState.Grace, life.State);
        Assert.Equal(LifeEffects.StopGrace | LifeEffects.Show | LifeEffects.Open, life.Reveal());
        Assert.Equal(LifeState.Shown, life.State);
    }

    [Fact]
    public void Revealed_again_before_the_devices_are_ready_it_waits_for_them_frame_first()
    {
        var life = new BoardLife();
        life.Reveal();
        life.Tuck();
        life.Folded();
        Assert.Equal(LifeEffects.StopGrace | LifeEffects.Show | LifeEffects.Open, life.Reveal());
        Assert.Equal(LifeState.FrameFirst, life.State);
    }

    [Fact]
    public void Devices_finished_for_a_released_board_are_dropped()
    {
        var life = new BoardLife();
        life.Reveal();
        var stale = life.Generation;
        life.Tuck();
        life.Folded();
        life.GraceOver();
        Assert.Equal(LifeEffects.DropDevices, life.DevicesReady(stale));
        Assert.Equal(LifeState.Cold, life.State);
        Assert.False(life.HasDevices);
    }

    [Fact]
    public void Devices_from_an_older_worker_are_dropped_while_a_newer_one_runs()
    {
        var life = new BoardLife();
        life.Reveal();
        var stale = life.Generation;
        life.DeviceLost();
        Assert.Equal(LifeEffects.DropDevices, life.DevicesReady(stale));
        Assert.Equal(LifeState.FrameFirst, life.State);
        Assert.Equal(LifeEffects.DrawPrints, life.DevicesReady(life.Generation));
    }

    [Fact]
    public void A_failed_worker_leaves_the_board_frame_first_and_the_next_reveal_tries_again()
    {
        var life = new BoardLife();
        life.Reveal();
        Assert.Equal(LifeEffects.None, life.DevicesFailed(life.Generation));
        Assert.Equal(LifeState.FrameFirst, life.State);
        life.Tuck();
        life.Folded();
        var before = life.Generation;
        Assert.Equal(LifeEffects.StopGrace | LifeEffects.MakeDevices | LifeEffects.Show | LifeEffects.Open, life.Reveal());
        Assert.True(life.Generation > before);
    }

    [Fact]
    public void A_device_lost_while_down_is_a_cold_reveal_where_the_board_is()
    {
        var life = Shown();
        var before = life.Generation;
        Assert.Equal(
            LifeEffects.Release | LifeEffects.MakeFrame | LifeEffects.MakeDevices | LifeEffects.Show | LifeEffects.Place,
            life.DeviceLost());
        Assert.Equal(LifeState.FrameFirst, life.State);
        Assert.False(life.HasDevices);
        Assert.True(life.Generation > before);
        Assert.Equal(LifeEffects.DrawPrints, life.DevicesReady(life.Generation));
        Assert.Equal(LifeState.Shown, life.State);
    }

    [Fact]
    public void A_device_lost_while_tucked_releases_and_the_next_reveal_is_cold()
    {
        var life = InGrace();
        Assert.Equal(LifeEffects.Release | LifeEffects.StopGrace, life.DeviceLost());
        Assert.Equal(LifeState.Cold, life.State);
        Assert.Equal(Cold, life.Reveal());
    }

    [Fact]
    public void A_device_lost_while_folding_releases()
    {
        var life = Shown();
        life.Tuck();
        Assert.Equal(LifeEffects.Release, life.DeviceLost());
        Assert.Equal(LifeState.Cold, life.State);
        Assert.Equal(LifeEffects.None, life.Folded());
    }

    [Fact]
    public void Nothing_happens_to_a_cold_board_but_a_reveal()
    {
        var life = new BoardLife();
        Assert.Equal(LifeEffects.None, life.Tuck());
        Assert.Equal(LifeEffects.None, life.Folded());
        Assert.Equal(LifeEffects.None, life.GraceOver());
        Assert.Equal(LifeEffects.None, life.DeviceLost());
        Assert.Equal(LifeState.Cold, life.State);
    }

    static BoardLife Shown()
    {
        var life = new BoardLife();
        life.Reveal();
        life.DevicesReady(life.Generation);
        return life;
    }

    static BoardLife InGrace()
    {
        var life = Shown();
        life.Tuck();
        life.Folded();
        return life;
    }
}
