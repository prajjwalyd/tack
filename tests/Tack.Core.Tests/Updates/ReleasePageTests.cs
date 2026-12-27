using Tack.Core.Updates;

namespace Tack.Core.Tests.Updates;

public class ReleasePageTests
{
    [Theory]
    [InlineData(UpdatePhase.Available)]
    [InlineData(UpdatePhase.Downloading)]
    [InlineData(UpdatePhase.Installing)]
    public void A_new_version_has_its_page_until_it_is_installed(UpdatePhase phase)
    {
        var status = UpdateStatus.Found("1.2.3", 0) with { State = phase };

        Assert.Equal("https://github.com/prajjwalyd/tack/releases/tag/v1.2.3", ReleasePage.Of(status));
        Assert.Null(ReleasePage.Of(status with { Version = null }));
    }

    [Fact]
    public void With_no_new_version_to_install_there_is_none()
    {
        Assert.Null(ReleasePage.Of(UpdateStatus.Idle));
        Assert.Null(ReleasePage.Of(UpdateStatus.UpToDate(0)));
        Assert.Null(ReleasePage.Of(UpdateStatus.Found("1.2.3", 0).Failed("No connection")));
    }
}
