using Tack.Board.Prints;
using Tack.Core.Pinboard.Layout;
using Tack.Core.Prints;
using Tack.Core.Threading;
using Tack.Services.Pinboard;

namespace Tack.Board.Motion;

/// <summary>
/// The flight preview's card on an empty board: a blank photo print that is
/// never in the row nor known to the app, hung where a lone print hangs, so the
/// flight has somewhere to land and nothing is pinned. Nothing on the board
/// takes the pointer for it, and the empty board's card steps aside while it
/// hangs. It fades away by itself after a while, and the empty board's card
/// comes back; a new card, or the board hiding, takes it at once. UI thread only.
/// </summary>
/// <param name="hint">Shows the empty board's card again if the board is empty, as its layout does.</param>
sealed class BlankCard(BoardContext board, Flights flights, Leaving leaving, PrintMotions motions, Swings swings, Action hint)
{
    const string Id = "preview card";

    PrintItem? _card;
    IUiTimer? _going;

    /// <summary>A fresh card where a lone print hangs, the last one gone at once; it goes by itself <paramref name="hangMs"/> from now.</summary>
    public PrintItem Make(double hangMs)
    {
        Go();
        var print = new Print { Id = Id, Path = "", Kind = Kind.Image };
        var (w, h) = PrintSize.Of(print.Kind, 0, 0);
        _card = new PrintItem(print)
        {
            Tilt = Tilt.Next(board.Random), PinColor = PinPalette.ColorFor(Id), W = w, H = h, X = -w / 2, Y = RowLayout.Y,
        };
        if (board.Frame is { } frame)
        {
            frame.Hint.Show(false, animate: true, frame.Keyframer, board.Clock);
        }
        _going = board.Timers.Later(hangMs, Go);
        return _card;
    }

    /// <summary>The card fades away (at once while the board is tucked), and the empty board's card comes back.</summary>
    public void Go()
    {
        board.Timers.Cancel(_going);
        if (_card is not { } card)
        {
            return;
        }
        _card = null;
        flights.Abort(card);
        swings.Stop(card);
        motions.Forget(card);
        card.Leaving = true;
        leaving.Leave(card, Removal.Quiet);
        hint();
    }
}
