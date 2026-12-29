namespace Tack.Core.Tests;

/// <summary>Only the argument makes a start quiet: anything else a person might start Tack with opens Settings.</summary>
public class QuietStartTests
{
    [Theory]
    [InlineData(true, "--background")]
    [InlineData(true, "--other", "--BACKGROUND")]
    [InlineData(false)]
    [InlineData(false, "background")]
    [InlineData(false, @"C:\Pictures\a.png")]
    public void Is_asked_for_by_its_argument(bool quiet, params string[] args) => Assert.Equal(quiet, QuietStart.Asked(args));
}
