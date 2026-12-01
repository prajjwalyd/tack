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
    /// <summary>How much further than its own width a print must travel to lift.</summary>
    const double Step = 30;

    readonly HashSet<PrintItem> _lifting = [];

    /// <summary>Whether a print that moved <paramref name="dx"/> along the row lifts on the way.</summary>
    public static bool Lifts(PrintItem item, double dx) => Math.Abs(dx) > item.W + Step;

    public void Lift(PrintItem item)
    {
        if (item.View is not { } view || board.Keyframer is not { } keyframer)
        {
            return;
        }
        var ms = board.Clock.LayoutMs;
        var motion = new Timeline(ms, easing: CubicBezier.EaseInOut)
            .Key(0, Pose.None)
            .Key(0.45, new Pose { Y = -5, Scale = 1.03 })
            .Key(1, Pose.None)
            .Sample();
        view.Moving = true;
        _lifting.Add(item);
        keyframer.Play(motion, view.Hang.Drop, () => Land(item));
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
