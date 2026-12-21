using Tack.Board.Prints;
using Tack.Core.Pinboard.Motion;

namespace Tack.Board.Row;

/// <summary>
/// A print travelling further than a step along the row (a keep, a new
/// order) lifts a little on the way, above the prints it passes, and settles
/// as it arrives, as the XAML board's: on its drop layer, over one slide's time.
/// A print carried along the row rises to the same height and stays there
/// until it is let go. With less motion it only goes above the others.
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

    /// <summary>A print carried along the row rises as the lift does and stays up until <see cref="Lower"/>.</summary>
    public void Raise(PrintItem item)
    {
        if (item.View is not { } view || board.Keyframer is not { } keyframer)
        {
            return;
        }
        view.Moving = true;
        _lifting.Add(item);
        if (board.Revealed && !board.Reduced)
        {
            var ms = board.Clock.LayoutMs * RowMotions.LiftRise;
            keyframer.Transition(view.Hang.Drop, Channel.Y, RowMotions.LiftY, ms, CubicBezier.EaseInOut);
            keyframer.Transition(view.Hang.Drop, Channel.Scale, RowMotions.LiftScale, ms, CubicBezier.EaseInOut);
        }
    }

    /// <summary>The carried print is let go: it settles as the lift does at its end, at once with less motion.</summary>
    public void Lower(PrintItem item)
    {
        if (item.View is not { } view || board.Keyframer is not { } keyframer)
        {
            Land(item);
            return;
        }
        if (!board.Revealed || board.Reduced)
        {
            keyframer.Set(view.Hang.Drop, Channel.Y, 0);
            keyframer.Set(view.Hang.Drop, Channel.Scale, 1);
            Land(item);
            return;
        }
        var ms = board.Clock.LayoutMs * (1 - RowMotions.LiftRise);
        keyframer.Transition(view.Hang.Drop, Channel.Y, 0, ms, CubicBezier.EaseInOut);
        keyframer.Transition(view.Hang.Drop, Channel.Scale, 1, ms, CubicBezier.EaseInOut, done: () => Land(item));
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
