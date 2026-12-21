using Tack.Board.Prints;
using Tack.Board.Row;
using Tack.Core.Geometry;
using Tack.Core.Pinboard.Layout;
using Tack.Core.Pinboard.Motion;
using Tack.Core.Reveal;
using Tack.Services.Pinboard;

namespace Tack.Board.Motion;

/// <summary>
/// The flight's preview: a card flies onto the board from the middle of its
/// screen as a fresh snip does, through the flight itself (<see cref="Flights"/>),
/// and nothing is pinned or saved. The card is the newest print with a picture,
/// flown in again onto its own place with its own thumbnail, so the row stays
/// as it is; with none, the newest print with its paper alone; on an empty
/// board, a blank card that hangs a while where a lone print would
/// (<see cref="BlankCard"/>). Another preview flies the card again from the
/// middle. Never with the one-time tip. UI thread only.
/// </summary>
sealed class FlightPreview(BoardContext board, Flights flights, Arrivals arrivals, BlankCard blank)
{
    /// <summary>How wide the card's picture is as it lifts off, logical px: a modest snip, about as wide as a print's thumbnail is sharp.</summary>
    const double FromWidth = 360;

    public void Fly()
    {
        if (board.Frame is not { } frame)
        {
            return;
        }
        var card = Newest(board.Row.Items.Where(item => item.Print.Thumb is not null)) ?? Newest(board.Row.Items);
        if (card is null)
        {
            // Once landed, it hangs for the preview's hold.
            card = blank.Make(FlightTimes.At(board.Clock).SettledAt + MotionPreviews.HoldMs);
        }
        else
        {
            // Still in the air from the last preview, it starts again.
            flights.Abort(card);
            arrivals.ShowPrint(card);
        }
        var place = frame.Place;
        var (w, h) = (FromWidth, FromWidth * card.H / card.W);
        var from = new LogicalRect((place.LogicalWidth - w) / 2, (place.Size.H / place.Scale - h) / 2, w, h);
        card.Flight = new Flight(from, card.Print.Thumb?.Jpeg ?? [], Found: true, Tip: false, board.Clock.Scale);
        flights.FlyIn(card);
    }

    static PrintItem? Newest(IEnumerable<PrintItem> items)
    {
        var list = items.ToList();
        var index = RowOrder.Newest([.. list.Select(item => (item.Print.PinnedAt, item.AddedAt))]);
        return index < 0 ? null : list[index];
    }
}
