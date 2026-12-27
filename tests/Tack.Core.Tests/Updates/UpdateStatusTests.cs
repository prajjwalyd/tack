using Tack.Core.Updates;

namespace Tack.Core.Tests.Updates;

public class UpdateStatusTests
{
    [Fact]
    public void A_failure_keeps_the_last_good_time_and_drops_the_rest()
    {
        var found = UpdateStatus.Found("0.3.1", 1_000);
        Assert.Equal((UpdatePhase.Available, 1_000L), (found.State, found.CheckedAt!.Value));

        var checking = found.Checking();
        Assert.Equal((UpdatePhase.Checking, null), (checking.State, checking.Version));
        Assert.True(checking.Busy);

        var failed = checking.Failed("no luck");
        Assert.Equal((UpdatePhase.Error, "no luck", 1_000L), (failed.State, failed.Error, failed.CheckedAt!.Value));
        Assert.False(failed.Busy);
        Assert.Equal(2_000, UpdateStatus.UpToDate(2_000).CheckedAt);
    }

    [Fact]
    public void A_failed_install_keeps_the_version_but_not_the_progress()
    {
        var downloading = UpdateStatus.Found("0.3.1", 5) with { State = UpdatePhase.Downloading, Progress = 0.4 };

        var failed = downloading.Failed("no luck");

        Assert.Equal(("0.3.1", null), (failed.Version, failed.Progress));
    }

    [Fact]
    public void Nothing_is_checked_at_first()
    {
        Assert.Equal(UpdatePhase.Idle, UpdateStatus.Idle.State);
        Assert.Null(UpdateStatus.Idle.CheckedAt);
        Assert.False(UpdateStatus.Idle.Busy);
    }
}
