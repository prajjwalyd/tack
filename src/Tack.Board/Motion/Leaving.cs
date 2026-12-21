using Tack.Board.Feedback;
using Tack.Board.Prints;
using Tack.Core.Pinboard.Motion;
using Tack.Services.Pinboard;

namespace Tack.Board.Motion;

/// <summary>
/// Prints on their way off the board, as the XAML board's: a fall pops the
/// pin out with a pop and tumbles the print into the overhang; a quiet
/// removal is a short fade, as is a fall under reduced motion. A clear's
/// prints fall one after another, each after its stagger, and under reduced
/// motion simply go. The print's visuals go once its motion is over, or at
/// once while tucked or out of view; a tuck lets go of every print still
/// going, and Undo finishes one at once to hang it back. UI thread only.
/// </summary>
sealed class Leaving(BoardContext board, Sounds sounds)
{
    readonly HashSet<PrintItem> _going = [];

    /// <summary>
    /// Takes <paramref name="item"/> (already out of the row) off the board as
    /// <paramref name="how"/> says; a clear's print starts to fall after
    /// <paramref name="delayMs"/> (at Slow), unless it was out of view (not <paramref name="seen"/>).
    /// </summary>
    public void Leave(PrintItem item, Removal how, double delayMs = 0, bool seen = true)
    {
        // Out of view, or tucked, it simply goes; a clear under reduced motion too.
        if (!seen || item.View is not { } view || !board.Revealed || board.Keyframer is null || item.Hidden
            || (how == Removal.Clear && board.Reduced))
        {
            Gone(item);
            return;
        }
        view.Leaving = true;
        _going.Add(item);
        if (how == Removal.Clear && delayMs > 0)
        {
            board.Timers.Later(board.Clock.Scaled(delayMs), () =>
            {
                if (_going.Contains(item))
                {
                    Fall(item, how);
                }
            });
            return;
        }
        Fall(item, how);
    }

    /// <summary>The print with <paramref name="id"/> is coming back (Undo): if it is still on its way off, it is gone now.</summary>
    public void Finish(string id)
    {
        if (_going.FirstOrDefault(item => item.Id == id) is { } item)
        {
            Gone(item);
        }
    }

    /// <summary>The board has tucked, or let go of its frame: every print still on its way is gone now.</summary>
    public void ForgetAll()
    {
        foreach (var item in _going.ToArray())
        {
            Gone(item);
        }
    }

    void Fall(PrintItem item, Removal how)
    {
        if (item.View is not { } view || board.Keyframer is not { } keyframer)
        {
            Gone(item);
            return;
        }
        var clock = board.Clock;
        if (how == Removal.Quiet || board.Reduced)
        {
            var fade = how == Removal.Quiet ? LeaveMotions.Quiet(clock) : LeaveMotions.ReducedFall(clock);
            keyframer.Play(LeaveMotions.PinFade(clock).Sample(), view.Pin.Visual);
            keyframer.Play(fade.Sample(), view.Hang.Drop, () => Gone(item));
            if (how != Removal.Quiet)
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
