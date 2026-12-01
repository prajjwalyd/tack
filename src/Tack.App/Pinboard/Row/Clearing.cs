using Tack.App.Pinboard.Model;
using Tack.Core.Pinboard;
using Tack.Core.Prints;

namespace Tack.App.Pinboard.Row;

/// <summary>
/// Clear board, on the board: the unkept prints fall one after another, the
/// notice pill offers Undo, and Undo hangs each one back with the tilt and pin
/// colour it had, the row scrolled where it was. UI thread only.
/// </summary>
sealed class Clearing(BoardContext board) : BoardPart(board)
{
    /// <summary>Between one cleared print's fall and the next, ms at Slow. Class A.</summary>
    const double StaggerMs = 70;

    /// <summary>The last clear's tilts and pin colours, by print id, kept for Undo until the pill goes.</summary>
    Dictionary<string, (double Tilt, PinColor Color)> _looks = [];

    /// <summary>
    /// The app cleared <paramref name="prints"/>: <paramref name="remove"/> takes
    /// each off the board, and the pill offers <paramref name="undo"/> until it
    /// goes, then calls <paramref name="dismiss"/>.
    /// </summary>
    public void Clear(IReadOnlyList<Print> prints, Action undo, Action dismiss, Action<string> remove)
    {
        var looks = new Dictionary<string, (double Tilt, PinColor Color)>();
        _looks = looks;
        var scroll = Board.State.ScrollPosition;
        for (var n = 0; n < prints.Count; n++)
        {
            if (Board.State.Find(prints[n].Id) is { } item)
            {
                looks[item.Id] = (item.Tilt, item.PinColor);
                item.ClearDelayMs = n * StaggerMs;
                remove(item.Id);
            }
        }
        Board.Parts.NoticePill.Cleared(prints.Count, () =>
        {
            undo();
            Board.Queue.TryEnqueue(() => Restored(prints.Count, scroll));
        }, () =>
        {
            dismiss();
            looks.Clear();
        });
    }

    /// <summary>
    /// A new print is about to join the row: if Undo brought it back, it gets
    /// the looks it had and, once it is in, drops back onto its pin.
    /// </summary>
    public void Joining(BoardItem item)
    {
        if (!_looks.Remove(item.Id, out var look))
        {
            return;
        }
        item.Tilt = look.Tilt;
        item.PinColor = look.Color;
        item.Settled = true;
        Board.Queue.TryEnqueue(() =>
        {
            if (Board.State.Find(item.Id) == item && !item.Leaving)
            {
                Board.Parts.PrintMotions.Restore(item);
            }
        });
    }

    /// <summary>Every restored print is in: lay the row out at once, back where it was scrolled.</summary>
    void Restored(int count, double scroll)
    {
        var parts = Board.Parts;
        parts.Row.FlushOrder();
        parts.Row.Layout(instant: true);
        parts.Scroller.ScrollTo(scroll);
        parts.Announcer.Say($"Restored {count} {(count == 1 ? "item" : "items")}");
    }
}
