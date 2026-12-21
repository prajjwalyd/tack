using Tack.Windows.Startup;

namespace Tack.Windows.Tests.Startup;

public sealed class TackPackageTests
{
    const string Store = "PrajjwalYadav.Tack-Pinboard_0.4.0.0_x64__8wekyb3d8bbwe";
    const string Terminal = "Microsoft.WindowsTerminal_1.21.0.0_x64__8wekyb3d8bbwe";

    [Fact]
    public void Only_Tacks_own_package_is_Tacks()
    {
        Assert.True(TackPackage.IsTacks(Store));
        Assert.False(TackPackage.IsTacks(Terminal));
        Assert.False(TackPackage.IsTacks("PrajjwalYadav.Tack-PinboardBeta_1.0.0.0_x64__abc"));
    }

    [Fact]
    public void The_family_name_is_the_name_and_the_publisher_id() =>
        Assert.Equal("PrajjwalYadav.Tack-Pinboard_8wekyb3d8bbwe", TackPackage.FamilyName(Store));

    [Fact]
    public void The_tests_run_unpackaged() => Assert.False(TackPackage.Packaged);

    [Fact]
    public void Tacks_own_package_is_never_escaped() =>
        Assert.Null(PackageContainer.Host(Store, () => throw new InvalidOperationException("the walk is not needed")));

    [Fact]
    public void Another_apps_package_is_escaped() =>
        Assert.Equal(Terminal, PackageContainer.Host(Terminal, () => null));

    [Fact]
    public void Without_a_package_the_nearest_packaged_ancestor_is_escaped()
    {
        Assert.Equal(Terminal, PackageContainer.Host(null, () => Terminal));
        Assert.Null(PackageContainer.Host(null, () => null));
    }
}
