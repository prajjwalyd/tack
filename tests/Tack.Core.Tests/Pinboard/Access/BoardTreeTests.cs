using Tack.Core.Notes;
using Tack.Core.Pinboard.Access;
using Tack.Core.Pinboard.Words;
using Tack.Core.Prints;

namespace Tack.Core.Tests.Pinboard.Access;

/// <summary>The board's screen-reader tree: the list, its items and buttons, the status line and the tip.</summary>
public class BoardTreeTests
{
    static readonly long Now = new DateTimeOffset(2026, 10, 22, 15, 30, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();

    static Print Shot(string id, bool kept = false) => new() { Id = id, Path = $"{id}.png", PinnedAt = Now - 120_000, KeptAt = kept ? Now : null };

    static Print Note(string id, string text) => Shot(id) with { Kind = Kind.Note, Note = new NoteBody(text, null, null, Truncated: false) };

    static AccessTree Tree(bool tip = false, params Print[] prints) =>
        BoardTree.Build([.. prints.Select((print, index) => new AccessPrint(print, index))], tip);

    static string Name(AccessNode node, string status = "") => BoardTree.NameOf(node, status, Now);

    [Fact]
    public void Update_is_a_named_focusable_button_even_without_the_broom()
    {
        Assert.Null(Tree().Find(BoardTree.UpdateKey));
        var tree = BoardTree.Build([], false, update: "Update to 1.2.3");
        var button = Assert.Single(tree.Top[0].Children);
        Assert.Equal(BoardTree.UpdateKey, button.Key);
        Assert.Equal(AccessRole.Button, button.Role);
        Assert.True(BoardTree.IsFocusable(button.Part));
        Assert.Equal("Update to 1.2.3", Name(button));

        var both = BoardTree.Build([], false, clear: 1, update: "Update to 1.2.3");
        Assert.Equal([AccessPart.Update, AccessPart.Clear], both.Top[0].Children.Select(node => node.Part));
    }

    [Fact]
    public void The_board_is_a_list_then_the_status_line()
    {
        var tree = Tree();
        Assert.Equal([AccessPart.Board, AccessPart.Status], tree.Top.Select(node => node.Part));
        Assert.Equal(AccessRole.List, tree.Top[0].Role);
        Assert.Equal(AccessRole.Text, tree.Top[1].Role);
        Assert.Equal("Tack board", Name(tree.Top[0]));
        Assert.Equal("TackBoard", BoardTree.ClassNameOf(AccessPart.Board));
    }

    [Fact]
    public void An_empty_board_says_how_to_fill_it_and_a_full_one_says_nothing_more()
    {
        var board = Tree().Top[0];
        Assert.Empty(board.Children);
        Assert.Equal(Labels.EmptyBoard, BoardTree.DescriptionOf(board, 0));
        Assert.Equal("", BoardTree.DescriptionOf(board, 3));
    }

    [Fact]
    public void Each_print_is_an_item_in_row_order_with_Keep_then_Unpin()
    {
        var tree = Tree(false, Shot("a", kept: true), Note("b", "Standup moved to ten"), Shot("c"));
        var items = tree.Top[0].Children;
        Assert.Equal(["print/a", "print/b", "print/c"], items.Select(node => node.Key));
        Assert.All(items, item => Assert.Equal(AccessRole.ListItem, item.Role));
        Assert.Equal("Screenshot, 2 minutes ago, kept", Name(items[0]));
        Assert.Equal("Note: Standup moved to ten, 2 minutes ago", Name(items[1]));
        Assert.Equal(["Stop keeping", "Unpin"], items[0].Children.Select(button => Name(button)));
        Assert.Equal(["Keep", "Unpin"], items[2].Children.Select(button => Name(button)));
        Assert.All(items.SelectMany(item => item.Children), button => Assert.Equal(AccessRole.Button, button.Role));
    }

    [Fact]
    public void Only_the_listed_prints_are_items_and_each_keeps_its_place_in_the_row()
    {
        var tree = BoardTree.Build([new AccessPrint(Shot("x"), 4), new AccessPrint(Shot("y"), 5)], tip: false);
        Assert.Equal([4, 5], tree.Top[0].Children.Select(node => node.Index));
    }

    [Fact]
    public void The_status_line_holds_what_was_last_said()
    {
        var status = Tree().Find(BoardTree.StatusKey)!;
        Assert.Equal("Copied", Name(status, "Copied"));
        Assert.Equal("", Name(status));
    }

    [Fact]
    public void The_tip_comes_last_with_its_words_and_a_close_button()
    {
        var tree = Tree(tip: true, Shot("a"));
        var tip = tree.Top[^1];
        Assert.Equal(AccessRole.Group, tip.Role);
        Assert.Equal("Tip", Name(tip));
        Assert.Equal([AccessRole.Text, AccessRole.Button], tip.Children.Select(node => node.Role));
        Assert.Equal(Labels.TipWords, Name(tip.Children[0]));
        Assert.Equal("Close", Name(tip.Children[1]));
        Assert.DoesNotContain(Tree(tip: false).Top, node => node.Part == AccessPart.Tip);
    }

    [Fact]
    public void Only_prints_and_the_tip_s_close_button_take_the_keyboard()
    {
        Assert.True(BoardTree.IsFocusable(AccessPart.Print));
        Assert.True(BoardTree.IsFocusable(AccessPart.TipClose));
        Assert.False(BoardTree.IsFocusable(AccessPart.Board));
        Assert.False(BoardTree.IsFocusable(AccessPart.Keep));
    }

    [Fact]
    public void The_tree_is_walked_by_parent_child_and_sibling()
    {
        var tree = Tree(true, Shot("a"), Shot("b"));
        Assert.Equal(BoardTree.BoardKey, tree.FirstChild(null)!.Key);
        Assert.Equal(BoardTree.TipKey, tree.LastChild(null)!.Key);
        Assert.Null(tree.Parent(BoardTree.BoardKey));
        Assert.Equal("print/a", tree.FirstChild(BoardTree.BoardKey)!.Key);
        Assert.Equal("print/b", tree.Next("print/a")!.Key);
        Assert.Null(tree.Next("print/b"));
        Assert.Null(tree.Previous("print/a"));
        Assert.Equal(BoardTree.UnpinKey("b"), tree.LastChild("print/b")!.Key);
        Assert.Equal("print/b", tree.Parent(BoardTree.KeepKey("b"))!.Key);
        Assert.Equal(BoardTree.StatusKey, tree.Next(BoardTree.BoardKey)!.Key);
        Assert.Null(tree.Find("print/gone"));
        Assert.Null(tree.Next("print/gone"));
        Assert.Null(tree.FirstChild(BoardTree.StatusKey));
    }

    [Fact]
    public void The_broom_follows_the_prints_and_says_how_many_it_clears()
    {
        var tree = BoardTree.Build([new AccessPrint(Shot("a"), 0)], tip: false, clear: 1);
        var clear = tree.LastChild(BoardTree.BoardKey)!;
        Assert.Equal(AccessPart.Clear, clear.Part);
        Assert.Equal(AccessRole.Button, clear.Role);
        Assert.Equal("Clear 1 unkept item", Name(clear));
        Assert.Equal("TackPrintButton", BoardTree.ClassNameOf(AccessPart.Clear));
        Assert.True(BoardTree.IsFocusable(AccessPart.Clear));
        Assert.Equal("Clear 3 unkept items", Name(clear with { Count = 3 }));
        Assert.Null(BoardTree.Build([], tip: false, clear: 0).Find(BoardTree.ClearKey));
    }

    [Fact]
    public void Undo_follows_the_status_line_only_while_it_is_offered()
    {
        var tree = BoardTree.Build([], tip: true, clear: 0, undo: true);
        Assert.Equal([AccessPart.Board, AccessPart.Status, AccessPart.Undo, AccessPart.Tip], tree.Top.Select(node => node.Part));
        Assert.Equal("Undo", Name(tree.Find(BoardTree.UndoKey)!));
        Assert.Equal("Button", BoardTree.ClassNameOf(AccessPart.Undo));
        Assert.Null(Tree(true).Find(BoardTree.UndoKey));
    }

    [Fact]
    public void Clear_s_words_count_items()
    {
        Assert.Equal("Board cleared", ClearLabels.Shown);
        Assert.Equal("Cleared 4 items. Undo available.", ClearLabels.Said(4));
        Assert.Equal("Restored 4 items", ClearLabels.Restored(4));
        Assert.Equal("Clear 1 item", ClearLabels.Tip(1));
        Assert.Equal("Clear 3 items", ClearLabels.Tip(3));
    }
}
