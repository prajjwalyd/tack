using Tack.Board.Prints;
using Tack.Core.Pinboard.Motion;

namespace Tack.Board.Row;

/// <summary>
/// A print travelling further than a step along the row (a keep, a new
/// order) lifts a little on the way, above the prints it passes, and settles
/// as it arrives, as the XAML board's: on its drop layer, over one slide's time.
/// </summary>
sealed class ReorderLift(BoardContext board)
{
    readonly HashSet<PrintItem> _lifting = [];

    /// <summary>Whether a print that moved <paramref name="dx"/> along the row lifts on the way.</summary>
    public static bool Lifts(PrintItem item, double dx) => RowMotions.Lifts(item.W, dx);

    public void Lift(PrintItem item)
    {
        if (item.View is not { } view || board.Keyframer is not { } keyframer)
        {
            return;
        }
        view.Moving = true;
        _lifting.Add(item);
        keyframer.Play(RowMotions.Lift(board.Clock.LayoutMs).Sample(), view.Hang.Drop, () => Land(item));
    }

    /// <summary>Every lift cut short by a tuck is put down, once the motions are cancelled.</summary>
    public void Settle()
    {
        foreach (var item in _lifting.ToArray())
        {
            if (item.View is { } view && board.Keyframer is { } keyframer)
            {
                keyframer.Set(view.Hang.Drop, Channel.Y, 0);
                keyframer.Set(view.Hang.Drop, Channel.Scale, 1);
            }
            Land(item);
        }
    }

    void Land(PrintItem item)
    {
        _lifting.Remove(item);
        if (item.View is { } view)
        {
            view.Moving = false;
        }
    }
}
