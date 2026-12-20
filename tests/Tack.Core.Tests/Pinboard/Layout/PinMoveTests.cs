using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Layout;

namespace Tack.Core.Tests.Pinboard.Layout;

/// <summary>
/// The pins after a print is moved along the row by hand, as the board settles
/// them when it is let go: the moved print counts as not yet settled, so on a
/// clash its pin is the one that changes, and every other print keeps its colour.
/// </summary>
public class PinMoveTests
{
    const PinColor Red = PinColor.Terracotta, Blue = PinColor.Sage, Violet = PinColor.Ink, Lemon = PinColor.Sand, White = PinColor.Graphite;

    [Fact]
    public void A_print_let_go_between_pins_of_its_colour_changes_its_own()
    {
        // The last blue, let go beside the other: Red Blue Blue Lemon.
        var after = Drop([Red, Blue, Lemon, Blue], from: 3, to: 2);
        Assert.Equal([Red, Blue, Violet, Lemon], after);
    }

    [Fact]
    public void A_print_let_go_where_it_clashes_with_nothing_keeps_its_colour()
    {
        var after = Drop([Red, Blue, Violet, Lemon], from: 0, to: 2);
        Assert.Equal([Blue, Violet, Red, Lemon], after);
    }

    [Fact]
    public void A_print_moved_to_the_left_of_its_twin_changes_its_own_not_the_twin()
    {
        var after = Drop([Red, Violet, Lemon, Violet, White], from: 1, to: 2);
        Assert.Equal([Red, Lemon, Red, Violet, White], after);
    }

    [Fact]
    public void Closing_its_gap_brings_two_pins_together_and_the_right_one_changes()
    {
        // Red Blue Red: Blue moved away leaves the reds side by side. Only a pin
        // there can settle that, and the right one does, as for any two pins already seen.
        var after = Drop([Red, Blue, Red, Lemon], from: 1, to: 3);
        Assert.Equal([Red, Blue, Lemon, Blue], after);
    }

    [Fact]
    public void Kept_prints_are_brass_and_never_change_for_a_move()
    {
        PinSlot[] row = [new(Red, true, true), new(Red, true, true), new(Blue, false, true), new(Violet, false, true)];
        var moved = Move(row, 3, 2);
        moved[2] = moved[2] with { Settled = false };
        Assert.Equal([Red, Red, Violet, Blue], PinPalette.Fix(moved));
    }

    [Fact]
    public void Any_move_keeps_neighbours_apart_and_changes_at_most_the_moved_pin_and_one_across_its_gap()
    {
        var random = new Random(17);
        for (var round = 0; round < 2000; round++)
        {
            var row = Valid(random, random.Next(2, 12));
            var (from, to) = (random.Next(row.Length), random.Next(row.Length));
            var order = Enumerable.Range(0, row.Length).ToList();
            order.RemoveAt(from);
            order.Insert(to, from);
            var after = Drop(row, from, to);

            for (var i = 1; i < after.Length; i++)
            {
                Assert.NotEqual(after[i - 1], after[i]);
            }
            var changed = order.Select((was, i) => (was, i)).Where(p => after[p.i] != row[p.was]).Select(p => p.was).ToList();
            // Its old neighbours meet where it was; the right one of them may have to give way.
            var gap = from + 1 < row.Length && from > 0 && row[from - 1] == row[from + 1] && from != to ? from + 1 : -1;
            Assert.All(changed, was => Assert.True(was == from || was == gap, $"print {was} changed in {string.Join(",", row)} moving {from} to {to}"));
        }
    }

    [Fact]
    public void A_move_given_up_puts_every_pin_back_as_it_was()
    {
        var random = new Random(5);
        for (var round = 0; round < 500; round++)
        {
            var row = Valid(random, random.Next(2, 12));
            // Carried, nothing is settled again; given up, the old order is settled as it stands.
            Assert.Equal(row, PinPalette.Fix([.. row.Select(c => new PinSlot(c, false, true))]));
        }
    }

    /// <summary>The colours after moving <paramref name="from"/> to <paramref name="to"/> and letting it go.</summary>
    static PinColor[] Drop(PinColor[] colors, int from, int to)
    {
        var row = Move([.. colors.Select(c => new PinSlot(c, false, true))], from, to);
        if (from != to)
        {
            row[to] = row[to] with { Settled = false };
        }
        return PinPalette.Fix(row);
    }

    static PinSlot[] Move(PinSlot[] row, int from, int to)
    {
        var list = row.ToList();
        var slot = list[from];
        list.RemoveAt(from);
        list.Insert(to, slot);
        return [.. list];
    }

    /// <summary>A row of <paramref name="count"/> unkept pins, no two neighbours alike.</summary>
    static PinColor[] Valid(Random random, int count) =>
        PinPalette.Fix([.. Enumerable.Range(0, count).Select(_ => new PinSlot((PinColor)random.Next(5), false, false))]);
}
