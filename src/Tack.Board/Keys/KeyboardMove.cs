using Tack.Board.Feedback;
using Tack.Board.Prints;
using Tack.Board.Row;
using Tack.Core.Pinboard.Words;

namespace Tack.Board.Keys;

/// <summary>
/// The focused print moved along the row from the keyboard (Ctrl with the
/// arrows, Home or End), as a drag along the row moves it: within its group,
/// on the board at once (travelling far, it lifts on the way, as a keep's
/// move does; on a clash its pin, not a neighbour's, changes colour), then
/// asked of the app, which saves it and tells the phone. A screen reader
/// hears where it went, and the row scrolls to keep it in view. UI thread only.
/// </summary>
sealed class KeyboardMove(BoardContext board, Action<IReadOnlyList<string>> apply, Announcer announcer)
{
    /// <summary>Moves <paramref name="item"/> toward <paramref name="target"/> in the row, as far as its group goes.</summary>
    public void Move(PrintItem item, int target)
    {
        var row = board.Row;
        var from = row.IndexOf(item);
        var (first, last) = row.GroupOf(item);
        var to = Math.Clamp(target, first, last);
        if (from < 0 || to == from || item.Leaving)
        {
            return;
        }
        List<string> ids = [.. row.Items.Select(each => each.Id)];
        ids.RemoveAt(from);
        ids.Insert(to, item.Id);
        PrintRow.Yield(item);
        apply(ids);
        board.Actions.Move(item.Id, to);
        announcer.Say(Labels.Moved(to + 1, ids.Count));
        board.Input.Sight.Scroller.Show(item, instant: !board.Revealed);
    }
}
