using Tack.Board.Feedback;
using Tack.Board.Prints;
using Tack.Core.Pinboard.Motion;
using Tack.Core.Prints;
using Windows.UI.Composition;

namespace Tack.Board.Motion;

/// <summary>
/// How prints move, as the XAML board's print motions: the pin-on as they
/// arrive, the keep press as the app's keep comes back (the row's new order
/// waits for it), the glint across a kept pin, the copied check and its
/// nudge, and the refreshed picture's flash; the swings and the breeze are
/// <see cref="Swings"/> and <see cref="Gusts"/>, the leaving
/// <see cref="Leaving"/>. Under reduced motion they fade instead. Every
/// layer a motion moved is put back at rest once the board has tucked
/// (<see cref="MotionRest"/>). UI thread only.
/// </summary>
sealed class PrintMotions(BoardContext board, Sounds sounds, Swings swings)
{
    /// <summary>Prints whose layers a motion has moved since the last tuck.</summary>
    readonly HashSet<PrintItem> _touched = [];

    MotionClock Clock => board.Clock;

    /// <summary>
    /// The arrival, the print already showing: held just above the cork,
    /// pressed down, then the pin drives in with a tock and the print swings
    /// against its tilt. Under reduced motion it fades in and the pin follows.
    /// </summary>
    public void PinOn(PrintItem item)
    {
        if (board.Wake(item) is not { } view)
        {
            return;
        }
        Touch(item);
        if (board.Reduced)
        {
            Play(BoardMotions.ReducedArrival(Clock), view.Hang.Drop);
            Play(BoardMotions.ReducedPin(Clock), view.Pin.Visual);
            board.Timers.Later(Clock.Scaled(BoardMotions.ReducedTockMs), () => Tock(item));
            return;
        }
        view.Arriving = true;
        var side = item.Tilt < 0 ? -1 : 1;
        var lean = side * (0.8 + board.Random.NextDouble() * 0.8);
        var pinAt = Clock.Scaled(BoardMotions.PinAtMs);
        Play(BoardMotions.PinOnDrop(Clock, lean), view.Hang.Drop);
        Play(BoardMotions.PinOnShade(Clock), view.Shade);
        Play(BoardMotions.PinDrop(Clock, pinAt), view.Pin.Visual);
        Play(BoardMotions.Dimple(Clock, PinVisual.ShadowOpacity), view.Pin.Shadow);
        board.Timers.Later(pinAt + Clock.Scaled(BoardMotions.TockAfterMs), () => Tock(item));
        board.Timers.Later(pinAt + Clock.Scaled(BoardMotions.ArrivedAfterMs), () => Arrived(item));
        view.Glint();
    }

    /// <summary>The print is on the cork: it leaves the arriving place and swings, against its tilt.</summary>
    public void Arrived(PrintItem item)
    {
        if (item.View is { } view)
        {
            view.Arriving = false;
        }
        swings.Nudge(item, -(item.Tilt < 0 ? -1 : 1) * BoardMotions.ArrivalSwing);
    }

    /// <summary>The pin goes into the cork, if the print is still pinned.</summary>
    public void Tock(PrintItem item)
    {
        if (!item.Leaving)
        {
            sounds.Tock();
        }
    }

    /// <summary>Plays <paramref name="timeline"/> on one of <paramref name="item"/>'s layers; a tuck puts the layer back at rest.</summary>
    public Playing? Play(PrintItem item, Timeline timeline, Visual layer, Action? done = null)
    {
        Touch(item);
        return Play(timeline, layer, done);
    }

    /// <summary>The board swings into the light: every kept pin in view glints.</summary>
    public void GlintAll()
    {
        foreach (var item in board.Row.Items.Where(item => !item.Hidden))
        {
            item.View?.Glint();
        }
    }

    /// <summary>The app copied the print: its check stamps on, and it swings a little with its tilt.</summary>
    public void Copied(PrintItem item)
    {
        Touch(item);
        item.View?.StampCopied();
        swings.Nudge(item, (item.Tilt < 0 ? -1 : 1) * BoardMotions.CopySwing);
    }

    /// <summary>The print changed: a new note or picture flashes in, and a kept change is pressed in.</summary>
    public void Updated(PrintItem item, Print old)
    {
        if (item.Print.Kept != old.Kept)
        {
            KeepPress(item, old.Kept);
        }
        if (!board.Revealed || board.Reduced || item.View is not { } view)
        {
            return;
        }
        if (item.Print.Note is { } note && !note.Equals(old.Note))
        {
            Play(item, BoardMotions.PaperFlash(Clock), view.Paper);
        }
        else if (item.Print.Thumb is { } thumb && !ReferenceEquals(thumb.Jpeg, old.Thumb?.Jpeg) && old.Thumb is not null)
        {
            Play(item, BoardMotions.PictureFlash(Clock), view.Sheen.Cover);
        }
    }

    /// <summary>Undo hung the print back: it drops onto its pin with a little spring, the pin following; under reduced motion it is simply there.</summary>
    public void Restore(PrintItem item)
    {
        if (!board.Revealed || board.Reduced || item.Leaving || board.Wake(item) is not { } view)
        {
            return;
        }
        Play(item, ClearMotions.RestoreDrop(Clock), view.Hang.Drop);
        Play(item, ClearMotions.RestorePin(Clock), view.Pin.Visual);
    }

    /// <summary>A print left: nothing of it waits to be put at rest.</summary>
    public void Forget(PrintItem item) => _touched.Remove(item);

    /// <summary>The board has tucked and every motion was cancelled where it was: every layer moved goes back at rest.</summary>
    public void Rest()
    {
        if (board.Keyframer is { } keyframer)
        {
            foreach (var item in _touched.Where(item => !item.Leaving))
            {
                MotionRest.Put(item, keyframer);
            }
        }
        _touched.Clear();
    }

    /// <summary>
    /// The app kept the print, or stopped: the pin is pressed in and springs
    /// back, the look flipping at the bottom of the press, and the row's new
    /// order waits for the press. Under reduced motion the look just fades
    /// over. Out of view, or tucked, it simply shows the new state.
    /// </summary>
    void KeepPress(PrintItem item, bool was)
    {
        if (item.View is not { } view)
        {
            return;
        }
        var kept = item.Print.Kept;
        if (!board.Revealed)
        {
            view.SetKept(kept);
            return;
        }
        view.SetKept(was);
        if (board.Reduced)
        {
            view.SetKept(kept, animate: true);
            return;
        }
        var press = Clock.Scaled(BoardMotions.KeepPressMs);
        Play(item, BoardMotions.KeepPin(Clock), view.Pin.Visual);
        Play(item, BoardMotions.KeepDrop(Clock), view.Hang.Drop);
        HoldOrder?.Invoke(press);
        board.Timers.Later(press * BoardMotions.KeepFlip, () =>
        {
            if (!item.Leaving)
            {
                view.SetKept(item.Print.Kept, animate: true);
            }
        });
    }

    /// <summary>The row's new orders wait this long (already scaled): a keep press is seen before the print moves.</summary>
    public event Action<double>? HoldOrder;

    void Touch(PrintItem item) => _touched.Add(item);

    Playing? Play(Timeline timeline, Visual layer, Action? done = null) =>
        board.Keyframer?.Play(timeline.Sample(), layer, done);
}
