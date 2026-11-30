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
    public void Anything_else_on_the_command_line_is_ignored()
    {
        Assert.Equal(("updates", false), SettingsLaunch.Parse(["--other", "--page", "updates", "stray"]));
        Assert.Equal((null, false), SettingsLaunch.Parse(["--page"]));
    }
}
