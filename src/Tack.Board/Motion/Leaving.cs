using Tack.Board.Feedback;
using Tack.Board.Prints;
using Tack.Core.Pinboard.Motion;
using Tack.Services.Pinboard;

namespace Tack.Board.Motion;

/// <summary>
/// Prints on their way off the board, as the XAML board's: a fall pops the
/// pin out with a pop and tumbles the print into the overhang; a quiet
/// removal is a short fade, as is a fall under reduced motion. The print's
/// visuals go once its motion is over, or at once while tucked or out of
/// view; a tuck lets go of every print still going. UI thread only.
/// </summary>
sealed class Leaving(BoardContext board, Sounds sounds)
{
    readonly HashSet<PrintItem> _going = [];

    /// <summary>Takes <paramref name="item"/> (already out of the row) off the board as <paramref name="how"/> says.</summary>
    public void Leave(PrintItem item, Removal how)
    {
        // Out of view, or tucked, it simply goes.
        if (item.View is not { } view || !board.Revealed || board.Keyframer is not { } keyframer || item.Hidden)
        {
            Gone(item);
            return;
        }
        view.Leaving = true;
        _going.Add(item);
        var clock = board.Clock;
        if (how != Removal.Fall || board.Reduced)
        {
            var fade = how == Removal.Fall ? LeaveMotions.ReducedFall(clock) : LeaveMotions.Quiet(clock);
            keyframer.Play(LeaveMotions.PinFade(clock).Sample(), view.Pin.Visual);
            keyframer.Play(fade.Sample(), view.Hang.Drop, () => Gone(item));
            if (how == Removal.Fall)
            {
                sounds.Pop();
            }
            return;
        }
        var direction = item.Tilt < 0 ? -1 : 1;
        var spin = LeaveMotions.MinSpin + board.Random.NextDouble() * (LeaveMotions.MaxSpin - LeaveMotions.MinSpin);
        keyframer.Play(LeaveMotions.FallPin(clock, direction).Sample(), view.Pin.Visual);
        sounds.Pop();
        keyframer.Play(LeaveMotions.FallDrop(clock, direction, spin).Sample(), view.Hang.Drop, () => Gone(item));
    }

    /// <summary>The board has tucked, or let go of its frame: every print still on its way is gone now.</summary>
    public void ForgetAll()
    {
        foreach (var item in _going.ToArray())
        {
            Gone(item);
        }
    }

    void Gone(PrintItem item)
    {
        _going.Remove(item);
        if (board.Frame is { } frame)
        {
            frame.Views.Drop(item);
        }
        else
        {
            item.View?.Dispose();
            item.View = null;
        }
    }
}
