using Tack.Core.Settings;

namespace Tack.Core.Tests.Settings;

/// <summary>The board's sizes: a few stops, today's in the middle, anything else snapped to the nearest.</summary>
public class BoardSizesTests
{
    [Fact]
    public void The_usual_size_is_a_stop_with_smaller_and_larger_ones_around_it()
    {
        Assert.Contains(BoardSizes.Default, BoardSizes.Stops);
        Assert.True(BoardSizes.Stops[0] < BoardSizes.Default && BoardSizes.Stops[^1] > BoardSizes.Default);
        Assert.Equal(BoardSizes.Stops.Order(), BoardSizes.Stops);
        Assert.Equal(1.0, BoardSizes.Scale(BoardSizes.Default));
    }

    [Theory]
    [InlineData(100, 100)]
    [InlineData(107, 100)]
    [InlineData(108, 115)]
    [InlineData(0, 85)]
    [InlineData(int.MaxValue, 130)]
    public void Any_value_snaps_to_the_nearest_stop(int given, int snapped) => Assert.Equal(snapped, BoardSizes.Snap(given));

    [Fact]
    public void The_scale_is_the_snapped_percentage() => Assert.Equal(1.15, BoardSizes.Scale(116), 6);
}
