using Tack.Core;

namespace Tack.Core.Tests;

public class AppIdentityTests
{
    [Fact]
    public void The_release_names_are_the_ones_tack_0_2_used()
    {
        var release = AppIdentity.For(development: false);

        Assert.Equal(@"Local\app.tack.board", release.MutexName);
        Assert.Equal("Tack", release.RunValueName);
    }

    [Fact]
    public void A_development_build_shares_no_name_with_the_installed_tack()
    {
        var release = AppIdentity.Release;
        var development = AppIdentity.For(development: true);

        Assert.NotEqual(release.MutexName, development.MutexName);
        Assert.NotEqual(release.RunValueName, development.RunValueName);
        Assert.NotEqual(release.DisplayName, development.DisplayName);
        Assert.NotEqual(release.LinkName, development.LinkName);
        Assert.NotEqual(release.SettingsMutexName, development.SettingsMutexName);
    }

    [Fact]
    public void The_pipe_and_settings_follow_the_mutex()
    {
        Assert.Equal("app.tack.board.link", AppIdentity.Release.LinkName);
        Assert.Equal(@"Local\app.tack.board.settings", AppIdentity.Release.SettingsMutexName);
        Assert.Equal("app.tack.board.dev.link", AppIdentity.Development.LinkName);
    }

    [Fact]
    public void The_host_window_is_named_after_its_copy_so_a_second_start_reaches_only_its_own()
    {
        Assert.Equal("app.tack.board", AppIdentity.Release.WindowName);
        Assert.Equal("app.tack.board.dev", AppIdentity.Development.WindowName);
        Assert.Equal("app.tack.board.dev.shot1", AppIdentity.Development.Instance("shot1").WindowName);
        Assert.NotEqual(AppIdentity.Development.Instance("manual").WindowName, AppIdentity.Development.Instance("shot1").WindowName);
    }

    [Fact]
    public void A_copy_run_beside_others_has_a_mutex_and_pipe_of_its_own_and_the_same_run_value()
    {
        var copy = AppIdentity.Development.Instance("shot1");

        Assert.Equal(@"Local\app.tack.board.dev.shot1", copy.MutexName);
        Assert.Equal("app.tack.board.dev.shot1.link", copy.LinkName);
        Assert.Equal(AppIdentity.Development.RunValueName, copy.RunValueName);
        Assert.Same(AppIdentity.Development, AppIdentity.Development.Instance(""));
        Assert.Same(AppIdentity.Development, AppIdentity.Development.Instance(null));
    }
}
