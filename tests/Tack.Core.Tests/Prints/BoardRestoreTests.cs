using Tack.Core.Prints;
using static Tack.Core.Tests.Prints.BoardFixture;

namespace Tack.Core.Tests.Prints;

public class BoardRestoreTests
{
    [Fact]
    public void Undo_restores_original_prints_and_order_around_kept_and_new_arrivals()
    {
        var board = new Board();
        PinMany(board, 0, 4);
        board.SetKept("2", true, Now + 10 * Min);
        var removed = board.Prints.Where(p => !p.Kept).ToArray();
        foreach (var print in removed)
        {
            board.Remove(print.Id);
        }
        PinMany(board, 20, 1);

        Assert.Equal(removed, board.Restore(removed));
        Assert.Equal(["2", "5", "4", "3", "1"], Ids(board));
        foreach (var print in removed)
        {
            Assert.Same(print, board.Find(print.Id));
        }
        Assert.True(board.Find("2")!.Kept);
    }

    [Fact]
    public void Undo_does_not_duplicate_a_file_repinned_during_the_grace_period()
    {
        var board = new Board();
        LiveNote(board, "note", "Keep this text", 0);
        var removed = board.Remove("1")!;
        LiveNote(board, "note", "Updated text", 1);

        Assert.Empty(board.Restore([removed]));
        Assert.Equal(["2"], Ids(board));
        Assert.Equal("Updated text", board.Find("2")!.Note!.Text);
    }

    [Fact]
    public void Undo_is_idempotent_and_preserves_tied_timestamp_order()
    {
        var board = new Board();
        Restored(board, "first", Now, null);
        Restored(board, "second", Now, null);
        var removed = board.Prints.ToArray();
        foreach (var print in removed)
        {
            board.Remove(print.Id);
        }

        board.Restore(removed);
        Assert.Empty(board.Restore(removed));
        Assert.Equal(["1", "2"], Ids(board));
        LiveNote(board, "new", "New note", 1);
        Assert.Equal(["3", "1", "2"], Ids(board));
    }
}
