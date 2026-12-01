using Tack.Board.Motion;
using Tack.Board.Prints;
using Tack.Core.Pinboard.Layout;
using Tack.Core.Pinboard.Motion;

namespace Tack.Board.Row;

/// <summary>
/// When new prints pin on, as the XAML board's arrivals. One that arrives
/// while the board is down pins on at once, or flies in if it was just
/// taken and the flight is on; if the board had to grow or the row to scroll
/// for it, it waits hidden until there is cork under it. One that arrives
/// while tucked waits hidden; at the next reveal only the newest of those
/// pins on, once the board is at rest (or flies in alongside the swing), and
/// the others simply appear. UI thread only.
/// </summary>
sealed class Arrivals(BoardContext board, PrintMotions motions, Action showTip)
{
    /// <summary>Of a slide, how much passes before a print waiting for room pins on.</summary>
    const double RoomShare = 0.4;

    readonly List<PrintItem> _awaiting = [];

    /// <summary>The flights, for prints just taken.</summary>
    public Flights? Flights { get; set; }

    /// <summary>Brings a print into view if the row scrolls; true if it had to move to show it.</summary>
    public Func<PrintItem, bool> ShowPrint { get; set; } = _ => false;

    /// <summary>A print came in to be pinned on, after the row was laid out with it; the board was <paramref name="widthBefore"/> wide.</summary>
    public void Arrived(PrintItem item, double widthBefore)
    {
        if (!board.Revealed)
        {
            Hide(item);
            _awaiting.Add(item);
            return;
        }
        var moved = ShowPrint(item);
        if (Flies(item))
        {
            Flights!.FlyIn(item);
            return;
        }
        if ((board.Row.Current.BoardWidth > widthBefore || moved) && !board.Reduced)
        {
            Hide(item);
            board.Timers.Later(board.Clock.LayoutMs * RoomShare, () => PinOnIfStill(item));
            return;
        }
        PinOn(item);
    }

    /// <summary>The board comes down (or was down, <paramref name="wasRevealed"/>): the backlog shows, its newest pinning on.</summary>
    public void Revealed(bool wasRevealed)
    {
        var backlog = _awaiting.Where(item => !item.Leaving).ToList();
        _awaiting.Clear();
        var index = RowOrder.Newest([.. backlog.Select(item => (item.Print.PinnedAt, item.AddedAt))]);
        if (index < 0)
        {
            return;
        }
        var newest = backlog[index];
        foreach (var item in backlog.Where(item => item != newest))
        {
            item.Flight = null;
            Unhide(item);
        }
        ShowPrint(newest);
        if (Flies(newest))
        {
            Flights!.FlyIn(newest);
            return;
        }
        board.Timers.Later(wasRevealed ? 0 : board.Clock.RestMs(board.Reduced), () => PinOnIfStill(newest));
    }

    /// <summary>The board goes up: prints whose pin-on had not run yet pin on at the next reveal instead.</summary>
    public void Tucking()
    {
        foreach (var item in board.Row.Items.Where(item => item.Hidden && !_awaiting.Contains(item)))
        {
            _awaiting.Add(item);
        }
    }

    public void Forget(PrintItem item) => _awaiting.Remove(item);

    /// <summary>
    /// The pin-on itself is the print motions' part; the print shows as it
    /// starts. A capture that would have flown brings its tip along, after a moment.
    /// </summary>
    public void PinOn(PrintItem item)
    {
        Unhide(item);
        motions.PinOn(item);
        var flight = item.Flight;
        item.Flight = null;
        if (flight?.Tip == true)
        {
            board.Timers.Later(board.Clock.Scaled(TipMotions.ReducedDelayMs), showTip);
        }
    }

    void PinOnIfStill(PrintItem item)
    {
        if (!item.Leaving)
        {
            PinOn(item);
        }
    }

    /// <summary>Keeps the print out of sight (still laid out) until its pin-on or flight shows it; it keeps its visuals wherever it is.</summary>
    void Hide(PrintItem item)
    {
        item.Hidden = true;
        if (board.Wake(item) is { } view)
        {
            view.Hidden = true;
        }
    }

    void Unhide(PrintItem item)
    {
        item.Hidden = false;
        if (item.View is { } view)
        {
            view.Hidden = false;
        }
    }

    /// <summary>Whether the print was just taken and flies in; with the flight off it waits for room and pins on like any other.</summary>
    bool Flies(PrintItem item) => item.Flight is not null && board.Look.Flight && Flights is not null;
}
