using Tack.Board.Prints;
using Tack.Board.Row;
using Tack.Core.Pinboard.Words;
using Tack.Core.Prints;
using Tack.Core.Threading;
using Tack.Services.Pinboard;

namespace Tack.Board;

/// <summary>
/// What the app's feed says of the prints, done to the board as the XAML
/// board's controller and row do it: a print added (pinned on, flown in, or
/// waiting for the next reveal), gone (falling or fading out, the row closing
/// the gap once it has started to go), changed (a keep pressed in, a new
/// picture flashed in), copied, and the row's new order (held back for a keep
/// press, prints travelling far lifting on the way). The board lays itself
/// out through <see cref="Lay"/>. UI thread only.
/// </summary>
sealed class BoardChanges(BoardContext board, BoardParts parts, Action<bool> lay)
{
    /// <summary>After a print starts to fall, before the row closes its gap. Class A.</summary>
    const double CloseGapMs = 120;

    IUiTimer? _gap;

    PrintRow Row => board.Row;

    /// <summary>The prints the app already had, in row order (the first reveal's snapshot).</summary>
    public void Synced(IReadOnlyList<Print> prints)
    {
        foreach (var print in prints)
        {
            if (Row.Find(print.Id) is null)
            {
                Row.Add(print, append: true);
            }
        }
        parts.Access.RowChanged();
    }

    public void Added(Print print, bool animate, Flight? flight)
    {
        if (Row.Find(print.Id) is not null)
        {
            Updated(print);
            return;
        }
        var item = Row.Add(print, append: false);
        item.Flight = animate ? flight : null;
        var widthBefore = Row.Current.BoardWidth;
        Lay(glide: true);
        parts.Access.RowChanged();
        if (animate)
        {
            parts.Arrivals.Arrived(item, widthBefore);
            parts.Announcer.Say(Labels.Pinned);
        }
    }

    public void Removed(string id, Removal how)
    {
        var index = Row.Find(id) is { } found ? Row.IndexOf(found) : -1;
        if (Row.Remove(id) is not { } item)
        {
            return;
        }
        board.Input.Removed([item]);
        parts.Keyboard.Removed(item, index);
        parts.Access.RowChanged();
        parts.Arrivals.Forget(item);
        parts.Flights.Abort(item);
        parts.Swings.Stop(item);
        parts.Gusts.Spare(item);
        parts.Motions.Forget(item);
        parts.Leaving.Leave(item, how);
        if (how == Removal.Fall && board.Revealed)
        {
            parts.Announcer.Say(Labels.Unpinned);
        }
        if (board.Revealed && !board.Reduced && how == Removal.Fall)
        {
            // Let the print start to go before the row closes the gap.
            board.Timers.Cancel(_gap);
            _gap = board.Timers.Later(board.Clock.Scaled(CloseGapMs), () => Lay(glide: true));
            return;
        }
        Lay(glide: true);
    }

    public void Updated(Print print)
    {
        if (Row.Find(print.Id) is not { } item)
        {
            return;
        }
        var old = item.Print;
        var resized = Row.Update(item, print);
        PrintViews.Paint(item, board.Theme(), board.Painting());
        if (resized)
        {
            Lay(glide: true);
        }
        parts.Motions.Updated(item, old);
        parts.Access.Updated(item, old);
        if (print.Kept != old.Kept)
        {
            // A keep moves the print in the row.
            parts.Access.RowChanged();
        }
        if (print.Kept != old.Kept && board.Revealed)
        {
            parts.Announcer.Say(Labels.KeptChanged(print.Kept));
        }
    }

    public void Copied(string id)
    {
        if (Row.Find(id) is { } item)
        {
            parts.Motions.Copied(item);
            parts.Announcer.Say(Labels.Copied);
        }
    }

    /// <summary>The app's new row order: every id, in order; it waits for a keep press under way.</summary>
    public void Reordered(IReadOnlyList<string> ids) => parts.Order.Offer(ids);

    /// <summary>The app's new row order, once any keep press holding it is over. Prints that travel further than a step lift on the way.</summary>
    public void ApplyOrder(IReadOnlyList<string> ids)
    {
        var before = Row.Items.ToDictionary(item => item, item => item.X);
        if (!Row.Order(ids))
        {
            return;
        }
        Lay(glide: true);
        parts.Access.RowChanged();
        if (!board.Revealed || board.Reduced)
        {
            return;
        }
        foreach (var item in Row.Items)
        {
            if (before.TryGetValue(item, out var from) && ReorderLift.Lifts(item, item.X - from))
            {
                parts.Lift.Lift(item);
            }
        }
    }

    /// <summary>The board goes up: a gap waiting to close closes now.</summary>
    public void Tucking()
    {
        if (_gap is not null)
        {
            board.Timers.Cancel(_gap);
            _gap = null;
            Lay(glide: false);
        }
    }

    void Lay(bool glide)
    {
        _gap = null;
        lay(glide);
        board.Input.Pointer.Hover.Relaid();
    }
}
