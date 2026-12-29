using Tack.Core.Pinboard.Look;

namespace Tack.Core.Tests.Pinboard.Look;

/// <summary>Twice the screen's pixels, so what lands between them stays crisp, up to a limit; never fewer than the screen has.</summary>
public class PaintDetailTests
{
    [Theory]
    [InlineData(1, 2)]
    [InlineData(1.25, 2.5)]
    [InlineData(1.5, 3)]
    [InlineData(1.75, 3)]
    [InlineData(2, 3)]
    [InlineData(3, 3)]
    [InlineData(3.5, 3.5)]
    public void Is_twice_the_screens_up_to_a_limit(double scale, double detail) => Assert.Equal(detail, PaintDetail.Of(scale));
}
