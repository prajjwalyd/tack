using Tack.Board.Feedback;
using Tack.Board.Keys;
using Tack.Board.Prints;
using Tack.Core.Geometry;
using Tack.Core.Pinboard.Access;
using Tack.Core.Pinboard.Input;

namespace Tack.Board.Access;

/// <summary>
/// The board as its screen-reader tree reads it: the prints the list holds
/// (those with visuals, so a long row is virtualized), the row's size, where
/// the keyboard's focus and the selection are, what the status line says,
/// whether the tip shows, and where each element is on the screen as the row is
/// scrolled now. UI thread only.
/// </summary>
sealed class AccessScene(BoardContext board, BoardKeyboard keys, TipSlip tip, NoticeSlip notice, Announcer announcer)
{
    /// <summary>The tree as the board is now.</summary>
    public AccessTree Build()
    {
        var row = board.Row.Items;
        var listed = new List<AccessPrint>();
        for (var i = 0; i < row.Count; i++)
        {
            if (row[i].View is not null)
            {
                listed.Add(new AccessPrint(row[i].Print, i));
            }
        }
        var clear = board.Frame?.Buttons.Broom.Shown == true ? board.Row.UnkeptCount : 0;
        return BoardTree.Build(listed, tip.Shows, clear, notice.OffersUndo, board.Frame?.Buttons.Update.Label);
    }

    /// <summary>How many prints the row holds, listed or not.</summary>
    public int Count => board.Row.Items.Count;

    /// <summary>What the status line says now.</summary>
    public string Line => announcer.Line;

    /// <summary>The element the keyboard's focus is on, if the board's window has the keyboard.</summary>
    public string? FocusKey => !keys.HasKeyboard ? null : keys.Focus.Stop switch
    {
        KeyStop.Tip => BoardTree.TipCloseKey,
        KeyStop.Update => BoardTree.UpdateKey,
        KeyStop.Clear => BoardTree.ClearKey,
        KeyStop.Undo => BoardTree.UndoKey,
        _ => keys.Focused is { } item ? BoardTree.PrintKey(item.Id) : null,
    };

    /// <summary>The selected print's element: the one with the keyboard's focus, the board's window having the keyboard or not.</summary>
    public string? SelectedKey => keys.Focused is { } item ? BoardTree.PrintKey(item.Id) : null;

    /// <summary>The print <paramref name="node"/> belongs to, while it is in the row.</summary>
    public PrintItem? ItemOf(AccessNode node) => node.Print is { } print ? board.Row.Find(print.Id) : null;

    /// <summary>Where <paramref name="node"/> is on the screen, physical px; null while the board has no frame.</summary>
    public Rect? Bounds(AccessNode node)
    {
        if (board.Frame is not { } frame || Logical(node, frame) is not { } rect)
        {
            return null;
        }
        return AccessBounds.OnScreen(rect, frame.Place.Position, frame.Place.Scale);
    }

    /// <summary>A print, or one of its buttons, scrolled past the board's sides.</summary>
    public bool Offscreen(AccessNode node) =>
        node.Print is not null && Index(node) is var index && index >= 0 && index < board.Row.Current.Count
            && AccessBounds.Offscreen(board.Row.Current, board.Input.Sight.Scroller.Position, index);

    /// <summary>The element at a point on the screen (physical px): a button, a print, the tip's parts, the list; null off the board.</summary>
    public string? KeyAt(int x, int y)
    {
        if (board.Frame is not { } frame)
        {
            return null;
        }
        var scale = frame.Place.Scale;
        var (lx, ly) = ((x - frame.Place.Position.X) / scale, (y - frame.Place.Position.Y) / scale);
        if (tip.CloseRect is { } close && Inside(close, lx, ly))
        {
            return BoardTree.TipCloseKey;
        }
        if (notice.UndoRect is { } undo && Inside(undo, lx, ly))
        {
            return BoardTree.UndoKey;
        }
        if (frame.Buttons.Update.Shown && Inside(frame.Buttons.UpdateRect, lx, ly))
        {
            return BoardTree.UpdateKey;
        }
        if (frame.Buttons.Broom.Shown && Inside(frame.Buttons.BroomRect, lx, ly))
        {
            return BoardTree.ClearKey;
        }
        if (tip.Area is { } area && area.Contains(x - frame.Place.Position.X, y - frame.Place.Position.Y))
        {
            return BoardTree.TipWordsKey;
        }
        var hit = board.Input.Sight.Hit(lx, ly);
        if (hit.Part == HitPart.Outside)
        {
            return null;
        }
        if (board.Input.Sight.ItemOf(hit) is not { View: not null } item)
        {
            return BoardTree.BoardKey;
        }
        var card = AccessBounds.Print(board.Row.Current, frame.StageX, board.Input.Sight.Scroller.Position, hit.Index);
        return Inside(AccessBounds.Button(card, unpin: false), lx, ly) ? BoardTree.KeepKey(item.Id)
            : Inside(AccessBounds.Button(card, unpin: true), lx, ly) ? BoardTree.UnpinKey(item.Id)
            : BoardTree.PrintKey(item.Id);
    }

    /// <summary>Brings <paramref name="node"/>'s print into view.</summary>
    public void Show(AccessNode node)
    {
        if (ItemOf(node) is { } item)
        {
            board.Input.Sight.Scroller.Show(item, instant: !board.Revealed);
        }
    }

    Core.Geometry.LogicalRect? Logical(AccessNode node, BoardFrame frame)
    {
        var row = board.Row.Current;
        switch (node.Part)
        {
            case AccessPart.Board:
                return AccessBounds.Board(frame.StageX, frame.Width);
            case AccessPart.Tip or AccessPart.TipWords when tip.Area is { } area:
                var scale = frame.Place.Scale;
                return new LogicalRect(area.X / scale, area.Y / scale, area.W / scale, area.H / scale);
            case AccessPart.TipClose:
                return tip.CloseRect;
            case AccessPart.Update:
                return frame.Buttons.UpdateRect;
            case AccessPart.Clear:
                return frame.Buttons.BroomRect;
            case AccessPart.Undo:
                return notice.UndoRect;
            case AccessPart.Print or AccessPart.Keep or AccessPart.Unpin when Index(node) is var index && index >= 0 && index < row.Count:
                var card = AccessBounds.Print(row, frame.StageX, board.Input.Sight.Scroller.Position, index);
                return node.Part == AccessPart.Print ? card : AccessBounds.Button(card, node.Part == AccessPart.Unpin);
            default:
                return null;
        }
    }

    /// <summary>The print's place in the row as laid out now (the tree's may be older).</summary>
    int Index(AccessNode node) => ItemOf(node) is { } item ? board.Row.IndexOf(item) : -1;

    static bool Inside(LogicalRect rect, double x, double y) => x >= rect.X && x < rect.X + rect.W && y >= rect.Y && y < rect.Y + rect.H;
}
