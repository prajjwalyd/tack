using Tack.Board.Feedback;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Words;
using Tack.Core.Prints;

namespace Tack.Board.Row;

/// <summary>
/// Clear board, on the board, as the XAML board's: the unkept prints fall one
/// after another, the notice pill offers Undo, and Undo hangs each one back
/// with the tilt and pin colour it had, the row laid out at once and scrolled
/// back where it was. UI thread only.
/// </summary>
sealed class Clearing(BoardContext board, NoticePill notice, Announcer announcer, OrderHold order)
{
    /// <summary>Between one cleared print's fall and the next, ms at Slow. Class A.</summary>
    const double StaggerMs = 70;

    /// <summary>The last clear's tilts and pin colours, by print id, kept for Undo until the pill goes.</summary>
    Dictionary<string, (double Tilt, PinColor Color)> _looks = [];

    /// <summary>Lays the board out, gliding or not: the board's own.</summary>
    public Action<bool> Lay { get; set; } = _ => { };

    /// <summary>
    /// The app cleared <paramref name="prints"/>: <paramref name="remove"/> takes
    /// each off the board after its stagger (ms at Slow), and the pill offers
    /// <paramref name="undo"/> until it goes, then calls <paramref name="dismiss"/>.
    /// </summary>
    public void Clear(IReadOnlyList<Print> prints, Action undo, Action dismiss, Action<string, double> remove)
    {
        var looks = new Dictionary<string, (double Tilt, PinColor Color)>();
        _looks = looks;
        var scroll = board.Input.Sight.Scroller.Position;
        // Taken before the prints go: under reduced motion the row closes up as each is taken off.
        var width = board.Frame?.Width ?? 0;
        for (var n = 0; n < prints.Count; n++)
        {
            if (board.Row.Find(prints[n].Id) is { } item)
            {
                looks[item.Id] = (item.Tilt, item.PinColor);
                remove(item.Id, n * StaggerMs);
            }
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

    /// <summary>Every restored print is in: the row is laid out at once, back where it was scrolled.</summary>
    void Restored(int count, double scroll)
    {
        order.Flush();
        Lay(false);
        board.Input.Sight.Scroller.ScrollTo(scroll);
        announcer.Say(ClearLabels.Restored(count));
    }
}
