using Tack.Core.Pinboard.Layout;

namespace Tack.Core.Tests.Pinboard.Layout;

/// <summary>The XAML board's stacking of a print's slot among its neighbours, which the composition board keeps.</summary>
public class SlotRankTests
{
    [Theory]
    [InlineData(false, false, false, false, SlotRank.Rest)]
    [InlineData(false, false, false, true, SlotRank.Moving)]
    [InlineData(false, false, true, true, SlotRank.Hovered)]
    [InlineData(false, true, true, true, SlotRank.Arriving)]
    [InlineData(true, true, true, true, SlotRank.Leaving)]
    [InlineData(true, false, false, false, SlotRank.Leaving)]
    public void The_highest_of_what_it_is_doing_wins(bool leaving, bool arriving, bool hovered, bool moving, int expected)
    {
        Assert.Equal(expected, SlotRank.Of(leaving, arriving, hovered, moving));
    }

    [Fact]
    public void A_leaving_print_is_over_an_arriving_one_over_the_hovered_over_a_moving_one_over_the_rest()
    {
        int[] order = [SlotRank.Rest, SlotRank.Moving, SlotRank.Hovered, SlotRank.Arriving, SlotRank.Leaving];
        Assert.Equal(order.Order(), order);
        Assert.Equal(order.Length, order.Distinct().Count());
    }
}
