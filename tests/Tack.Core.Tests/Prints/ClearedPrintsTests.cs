using Tack.Core.Prints;
using static Tack.Core.Tests.Prints.BoardFixture;

namespace Tack.Core.Tests.Prints;

public class ClearedPrintsTests
{
    [Fact]
    public void Clear_removes_unkept_prints_immediately_and_holds_them_pending()
    {
        var board = new Board();
        PinMany(board, 0, 3);
        board.SetKept("2", true, Now + 5 * Min);

        var batch = board.ClearUnkept();

        Assert.Equal(["2"], Ids(board));
        Assert.Equal(["3", "1"], Ids(batch.Prints));
        Assert.True(batch.Pending);
        Assert.True(board.Find("2")!.Kept);
    }

    [Fact]
    public void Undo_restores_records_and_order_and_a_late_expiry_cannot_recycle_them()
    {
        var board = new Board();
        PinMany(board, 0, 3);
        var before = board.Prints.ToArray();
        var batch = board.ClearUnkept();
        PinMany(board, 10, 1);

        Assert.Equal(before, batch.Undo(board));
        Assert.Equal(["4", "3", "2", "1"], Ids(board));
        Assert.False(batch.Pending);
        Assert.Empty(batch.Commit());
        Assert.Empty(batch.Undo(board));
    }

    [Fact]
    public void Expiry_hands_files_back_once_and_disables_late_Undo()
    {
        var board = new Board();
        LiveNote(board, "owned", "A note", 0);
        var batch = board.ClearUnkept();

        Assert.Equal(["1"], Ids(batch.Commit()));
        Assert.Empty(batch.Commit());
        Assert.Empty(batch.Undo(board));
        Assert.Empty(board.Prints);
    }

    [Fact]
    public void Second_clear_can_commit_the_first_without_disabling_Undo_for_the_second()
    {
        var board = new Board();
        PinMany(board, 0, 2);
        var first = board.ClearUnkept();
        PinMany(board, 10, 2);

        Assert.Equal(["2", "1"], Ids(first.Commit()));
        var second = board.ClearUnkept();
        Assert.Empty(first.Undo(board));
        second.Undo(board);

        Assert.Equal(["4", "3"], Ids(board));
        Assert.Empty(second.Commit());
    }

    [Fact]
    public void Repinning_a_cleared_file_does_not_duplicate_it_on_Undo()
    {
        var board = new Board();
        LiveNote(board, "same", "Original", 0);
        var batch = board.ClearUnkept();
        LiveNote(board, "same", "Repinned", 1);

        Assert.Empty(batch.Undo(board));
        Assert.Equal(["2"], Ids(board));
        Assert.Equal("Repinned", board.Find("2")!.Note!.Text);
    }

    [Fact]
    public void An_empty_or_all_kept_board_produces_no_files_to_recycle()
    {
        var board = new Board();
        Assert.Empty(board.ClearUnkept().Commit());
        PinMany(board, 0, 1);
        board.SetKept("1", true, Now + Min);

        Assert.Empty(board.ClearUnkept().Commit());
        Assert.Equal(["1"], Ids(board));
    }
}
