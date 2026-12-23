using Tack.Board.Feedback;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Words;
using Tack.Core.Prints;

namespace Tack.Board.Row;

/// <summary>
/// Clear board, on the board: the unkept prints in view fall one after another
/// (the rest simply go), the notice slip offers Undo, and Undo hangs each one
/// back with the tilt and pin colour it had, the board and its row gliding
/// open together, scrolled back where it was. UI thread only.
/// </summary>
sealed class Clearing(BoardContext board, NoticeSlip notice, Announcer announcer, OrderHold order)
{
    /// <summary>Between one cleared print's fall and the next, ms at Slow. Class A.</summary>
    const double StaggerMs = 70;

    /// <summary>The last clear's tilts and pin colours, by print id, kept for Undo until the slip goes.</summary>
    Dictionary<string, (double Tilt, PinColor Color)> _looks = [];

    /// <summary>Lays the board out, gliding or not: the board's own.</summary>
    public Action<bool> Lay { get; set; } = _ => { };

    /// <summary>
    /// The app cleared <paramref name="prints"/>: <paramref name="remove"/> takes
    /// each off the board after its stagger (ms at Slow), falling if it is in
    /// view, and the slip offers <paramref name="undo"/> until it goes, then
    /// calls <paramref name="dismiss"/>.
    /// </summary>
    public void Clear(IReadOnlyList<Print> prints, Action undo, Action dismiss, Action<string, double, bool> remove)
    {
        var looks = new Dictionary<string, (double Tilt, PinColor Color)>();
        _looks = looks;
        var scroll = board.Input.Sight.Scroller.Position;
        // Taken before the prints go: under reduced motion the row closes up as each is taken off.
        var width = board.Frame?.Width ?? 0;
        var inView = board.Row.Near(0).ToHashSet();
        var falls = 0;
        foreach (var print in prints)
        {
            if (board.Row.Find(print.Id) is not { } item)
            {
                continue;
            }
            looks[item.Id] = (item.Tilt, item.PinColor);
            // Only the prints in view take a turn: one out of view simply goes, with the stagger so far, so
            // the row closes up as the last print in view goes, never after a wait for the unseen ones.
            var seen = inView.Contains(item);
            remove(item.Id, (seen ? falls++ : Math.Max(0, falls - 1)) * StaggerMs, seen);
        }
        notice.Offer(prints.Count, width, () =>
        {
            undo();
            // The app's prints come back through the feed first; then the row settles where it was.
            board.Ui.Post(() => Restored(prints.Count, scroll));
        }, () =>
        {
            dismiss();
            looks.Clear();
        });
    }

    /// <summary>The looks a print brought back by Undo had, taken once; null for any other print.</summary>
    public (double Tilt, PinColor Color)? Joining(string id) => _looks.Remove(id, out var look) ? look : null;

    /// <summary>Every restored print is in: the row is laid out, still gliding open, back where it was scrolled.</summary>
    void Restored(int count, double scroll)
    {
        order.Flush();
        Lay(true);
        board.Input.Sight.Scroller.ScrollTo(scroll);
        announcer.Say(ClearLabels.Restored(count));
    }
}
