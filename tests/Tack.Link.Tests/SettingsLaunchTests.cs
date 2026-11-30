namespace Tack.Link.Tests;

public class SettingsLaunchTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("phone", true)]
    [InlineData("shortcuts", false)]
    [InlineData(null, true)]
    public void Settings_reads_the_page_and_quietness_tack_started_it_with(string? page, bool quietly)
    {
        Assert.Equal((page, quietly), SettingsLaunch.Parse(SettingsLaunch.Arguments(page, quietly)));
    }

    [Fact]
    public void The_top_of_the_list_needs_no_arguments()
    {
        Assert.Empty(SettingsLaunch.Arguments(null, false));
        Assert.Empty(SettingsLaunch.Arguments("", false));
    }

    [Fact]
    public void An_installed_program_finds_the_other_beside_it()
    {
        var found = SettingsLaunch.Find(@"C:\Users\me\AppData\Local\Tack\", "Tack.Settings.exe", "Tack.App", "Tack.Settings", _ => true);

        Assert.Equal(@"C:\Users\me\AppData\Local\Tack\Tack.Settings.exe", found);
    }

    [Fact]
    public void A_build_in_the_repository_finds_the_other_projects_build()
    {
        var bin = @"C:\src\tack\src\Tack.Settings\bin\x64\Debug\net10.0-windows10.0.26100.0\win-x64\";
        var tack = @"C:\src\tack\src\Tack.App\bin\x64\Debug\net10.0-windows10.0.26100.0\win-x64\Tack.exe";

        Assert.Equal(tack, SettingsLaunch.Find(bin, "Tack.exe", "Tack.Settings", "Tack.App", path => path == tack));
        Assert.Null(SettingsLaunch.Find(bin, "Tack.exe", "Tack.Settings", "Tack.App", _ => false));
        Assert.Null(SettingsLaunch.Find(@"C:\elsewhere\", "Tack.exe", "Tack.Settings", "Tack.App", path => path == tack));
    }

    [Fact]
    public void Anything_else_on_the_command_line_is_ignored()
    {
        Assert.Equal(("updates", false), SettingsLaunch.Parse(["--other", "--page", "updates", "stray"]));
        Assert.Equal((null, false), SettingsLaunch.Parse(["--page"]));
    }
}
