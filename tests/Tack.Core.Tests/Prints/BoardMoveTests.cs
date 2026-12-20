using Tack.Core.Prints;
using static Tack.Core.Tests.Prints.BoardFixture;

namespace Tack.Core.Tests.Prints;

public class BoardMoveTests
{
    [Fact]
    public void A_print_moves_along_the_rest_of_the_row()
    {
        var board = new Board();
        PinMany(board, 0, 4);
        Assert.Equal(["4", "3", "2", "1"], Ids(board));

        Assert.True(board.Move("1", 1));
        Assert.Equal(["4", "1", "3", "2"], Ids(board));
        Assert.True(board.Move("4", 3));
        Assert.Equal(["1", "3", "2", "4"], Ids(board));
    }

    [Fact]
    public void Moving_changes_no_print_s_age()
    {
        var board = new Board();
        PinMany(board, 0, 3);
        var pinned = board.Prints.ToDictionary(p => p.Id, p => p.PinnedAt);

        board.Move("1", 0);

        Assert.All(board.Prints, p => Assert.Equal(pinned[p.Id], p.PinnedAt));
        // The oldest is still the one that ages out first, wherever it hangs.
        var week = Now + History.MaxAgeMs;
        Assert.Equal(["1"], Ids(board.AgeOut(week)));
        Assert.Equal(["3", "2"], Ids(board));
    }

    [Fact]
    public void Kept_prints_move_only_among_the_kept()
    {
        var board = new Board();
        PinMany(board, 0, 4);
        board.SetKept("1", true, Now + 10 * Min);
        board.SetKept("2", true, Now + 11 * Min);
        Assert.Equal(["1", "2", "4", "3"], Ids(board));

        Assert.True(board.Move("1", 3));
        Assert.Equal(["2", "1", "4", "3"], Ids(board));
        // An unkept print never goes ahead of a kept one.
        Assert.True(board.Move("3", 0));
        Assert.Equal(["2", "1", "3", "4"], Ids(board));
        Assert.All(board.Prints.Take(2), p => Assert.True(p.Kept));
    }

    [Fact]
    public void A_move_nowhere_changes_nothing()
    {
        var board = new Board();
        PinMany(board, 0, 3);
        board.SetKept("1", true, Now + 10 * Min);

        Assert.False(board.Move("3", 1));
        // Alone in its group, a kept print has nowhere to go.
        Assert.False(board.Move("1", 2));
        Assert.False(board.Move("nope", 0));
        Assert.Equal(["1", "3", "2"], Ids(board));
        Assert.All(board.Prints, p => Assert.Null(p.PlacedAt));
    }

    [Fact]
    public void New_prints_still_join_at_the_front_of_a_moved_row()
    {
        var board = new Board();
        PinMany(board, 0, 3);
        board.Move("1", 0);

        PinMany(board, 10, 1);

        Assert.Equal(["4", "1", "3", "2"], Ids(board));
    }

    [Fact]
    public void Keeping_or_letting_go_forgets_where_a_print_was_moved_to()
    {
        var board = new Board();
        PinMany(board, 0, 4);
        board.Move("1", 0);
        Assert.NotNull(board.Find("1")!.PlacedAt);

        board.SetKept("1", true, Now + 10 * Min);
        Assert.Null(board.Find("1")!.PlacedAt);
        board.SetKept("1", false, Now + 11 * Min);

        // Back by when it was pinned, the oldest: behind the newer prints, and level
        // with 2, which the move had put at that time, so it goes first of the two.
        Assert.Null(board.Find("1")!.PlacedAt);
        Assert.Equal(["4", "3", "1", "2"], Ids(board));
    }

    [Fact]
    public void A_moved_row_comes_back_in_its_order()
    {
        var board = new Board();
        PinMany(board, 0, 4);
        board.SetKept("2", true, Now + 10 * Min);
        board.SetKept("3", true, Now + 11 * Min);
        board.Move("3", 0);
        board.Move("1", 2);
        var order = board.Prints.Select(p => p.Path).ToArray();

        // Saved in any order, the times alone put them back.
        var again = new Board();
        foreach (var print in board.Prints.Reverse())
        {
            again.Pin(print.Path, Thumb(800, 600), print.Origin, new Arrival.Restored(print.PinnedAt, print.KeptAt, print.PlacedAt), Now);
        }

        Assert.Equal(order, again.Prints.Select(p => p.Path));
    }

    [Theory]
    [InlineData(2, 5, 0, 0, 1)]
    [InlineData(2, 5, 1, 0, 1)]
    [InlineData(2, 5, 2, 2, 4)]
    [InlineData(2, 5, 4, 2, 4)]
    [InlineData(0, 3, 1, 0, 2)]
    [InlineData(3, 3, 2, 0, 2)]
    public void A_print_s_group_is_the_kept_prints_or_the_rest(int kept, int count, int index, int first, int last) =>
        Assert.Equal((first, last), RowPlaces.Group(kept, count, index));
}
