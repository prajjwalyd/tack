using Tack.Board.Drawing;
using Tack.Board.Prints;
using Tack.Core.Diagnostics;
using Tack.Core.Geometry;
using Tack.Core.Pinboard.Motion;
using Windows.UI.Composition;

namespace Tack.Board.Motion;

/// <summary>
/// A new capture's flight, as the XAML board's: it lifts off the screen
/// where it was taken, arcs into its slot shrinking and turning to its tilt,
/// and is pressed onto the felt as the pin drives in (<see cref="FlightPath"/>);
/// then the one-time tip, if asked for. A stand-in on the overlay carries the
/// picture until the print takes over. It takes off once its picture is
/// decoded, or with the paper alone a short wait after its decoding started,
/// and never before the board's devices are ready (a cold reveal); one with no
/// picture at all (a preview's card) flies with its paper alone at once. Under
/// reduced motion, or with nowhere to fly from, the print pins on plainly.
/// A tuck or the print leaving ends a flight at once. UI thread only.
/// </summary>
sealed class Flights(BoardContext board, PrintMotions motions, Action<PrintItem> pinOn, Action showTip)
{
    readonly Dictionary<PrintItem, Flying> _flying = [];

    /// <summary>Flies <paramref name="item"/> in with its flight, keeping it hidden until it takes off.</summary>
    public void FlyIn(PrintItem item)
    {
        var flight = item.Flight;
        if (flight is null || board.Reduced || !(flight.From.W > 0 && flight.From.H > 0))
        {
            DevTrace.Write($"flight: {item.Id} pins on plainly");
            pinOn(item);
            return;
        }
        item.Flight = null;
        item.Hidden = true;
        board.Wake(item);
        var flying = new Flying(item, flight);
        _flying[item] = flying;
        DevTrace.Write($"flight: {item.Id} waits for its picture{(board.Painting() is null ? " and the devices" : "")}");
        Decode(flying);
    }

    /// <summary>The devices are ready: flights waiting for them decode their pictures, or take off.</summary>
    public void DevicesReady()
    {
        foreach (var flying in _flying.Values.ToArray())
        {
            Decode(flying);
            Launch(flying);
        }
    }

    /// <summary>Ends <paramref name="item"/>'s flight at once, if it is flying (it left).</summary>
    public void Abort(PrintItem item)
    {
        if (!_flying.TryGetValue(item, out var flying))
        {
            return;
        }
        flying.Aborted = true;
        foreach (var motion in flying.Motions)
        {
            motion.Cancel();
        }
        Land(flying);
        if (item.View is { } view)
        {
            view.Arriving = false;
        }
    }

    /// <summary>The board tucks: every flight ends where it is.</summary>
    public void AbortAll()
    {
        foreach (var item in _flying.Keys.ToArray())
        {
            Abort(item);
        }
    }

    /// <summary>Less motion was asked for: a flight in the air ends where it is, and one yet to take off pins on plainly instead.</summary>
    public void Ground()
    {
        foreach (var flying in _flying.Values.ToArray())
        {
            Abort(flying.Item);
            if (!flying.Started && !flying.Item.Leaving)
            {
                pinOn(flying.Item);
            }
        }
    }

    /// <summary>
    /// Decodes the flight's picture off the UI thread, once the devices are
    /// ready; it takes off when it is, or with the paper alone if that takes
    /// longer than the wait, which starts with the decoding: on a cold reveal
    /// the time the devices take is not the picture's to lose. With no
    /// picture it takes off at once, with the paper alone.
    /// </summary>
    void Decode(Flying flying)
    {
        if (flying.Decoding || flying.Started || board.Painting() is not { } painting)
        {
            return;
        }
        flying.Decoding = true;
        if (flying.Flight.Jpeg.Length == 0)
        {
            flying.Waited = true;
            Launch(flying);
            return;
        }
        var wait = MotionClock.Fixed(FlightPath.DecodeWaitMs, "a wait on the picture's decoding, not choreography");
        flying.Timers.Add(board.Timers.Later(wait, () =>
        {
            flying.Waited = true;
            Launch(flying);
        }));
        var flight = flying.Flight;
        var width = (int)Math.Ceiling(Math.Max(flight.From.W, flying.Item.W * 1.1) * painting.Scale);
        FlightPicture.DecodeAsync(painting.Devices, flight.Jpeg, width).ContinueWith(task => board.Ui.Post(() =>
        {
            var picture = task.Result;
            if (picture is null || flying.Started || flying.Aborted)
            {
                picture?.Dispose();
                return;
            }
            flying.Picture = picture;
            Launch(flying);
        }), TaskScheduler.Default);
    }

    /// <summary>The picture is ready, or the wait for it is over, and the devices are: the flight takes off.</summary>
    void Launch(Flying flying)
    {
        if (flying.Started || flying.Aborted || (flying.Picture is null && !flying.Waited) || board.Painting() is not { } painting)
        {
            return;
        }
        flying.Started = true;
        Stop(flying);
        var item = flying.Item;
        if (item.Leaving || !board.Revealed || board.Frame is not { } frame || board.Wake(item) is not { } view)
        {
            // Never took off: it pins on at the next reveal.
            Drop(flying);
            return;
        }
        var flight = flying.Flight;
        var clock = new MotionClock();
        clock.SetScale(board.Clock.Scale);
        clock.SetScale(flight.MotionScale);
        // Where the print rests once the row has scrolled to show it.
        var rest = new LogicalRect(frame.StageX + frame.Width / 2 + item.X - board.Row.Scroll, item.Y, item.W, item.H);
        var lean = (item.Tilt < 0 ? -1 : 1) * (0.8 + board.Random.NextDouble() * 0.8);
        var path = new FlightPath(flight.From, rest, item.Tilt, lean, flight.Found, frame.Place.LogicalWidth, clock);
        CompositionDrawingSurface? surface = null;
        if (flying.Picture is { } picture)
        {
            surface = Upload.Surface(painting.Graphics, painting.Devices, picture);
            picture.Dispose();
            flying.Picture = null;
        }
        DevTrace.Write($"flight: {item.Id} takes off from {flight.From} to {rest}, {(surface is null ? "without" : "with")} its picture");
        var stand = new FlightStandIn(frame.Compositor, item, rest, surface, painting);
        flying.StandIn = stand;
        flying.Surface = surface;
        frame.Scene.Overlay.Children.InsertAtTop(stand.Anchor);
        stand.Home(frame.Scene, view.Slot, path.Times);
        frame.DrawWhole(true);

        var keyframer = frame.Keyframer;
        flying.Motions.Add(keyframer.Play(path.StandIn().Sample(), stand.Visual));
        flying.Motions.Add(keyframer.Play(path.Shade().Sample(), stand.Shade));
        flying.Motions.Add(keyframer.Play(path.Paper().Sample(), stand.Paper));
        flying.Motions.Add(keyframer.Play(path.Pin().Sample(), stand.Pin));
        // The print waits unseen and takes over as the stand-in touches the cork; its own pin drives in with the copy's.
        motions.Play(item, path.PrintHold(), view.Hang.Drop);
        motions.Play(item, path.Pin(), view.Pin.Visual);
        item.Hidden = false;
        view.Hidden = false;

        var times = path.Times;
        flying.Timers.Add(board.Timers.Later(times.PinAt, () => view.Arriving = true));
        flying.Timers.Add(board.Timers.Later(times.TockAt, () => motions.Tock(item)));
        flying.Timers.Add(board.Timers.Later(times.SettledAt, () =>
        {
            Land(flying);
            motions.Arrived(item);
            if (flight.Tip && !item.Leaving)
            {
                board.Timers.Later(times.TipDelay, showTip);
            }
        }));
    }

    /// <summary>The print has taken over: the stand-in goes.</summary>
    void Land(Flying flying)
    {
        Drop(flying);
        if (!_flying.Values.Any(other => other.StandIn is not null))
        {
            board.Frame?.DrawWhole(false);
        }
        if (flying.StandIn is { } stand)
        {
            stand.Anchor.Parent?.Children.Remove(stand.Anchor);
            stand.Dispose();
        }
        flying.Surface?.Dispose();
        (flying.StandIn, flying.Surface) = (null, null);
    }

    /// <summary>Forgets the flight: its timers stop and an unflown picture is let go.</summary>
    void Drop(Flying flying)
    {
        _flying.Remove(flying.Item);
        Stop(flying);
        flying.Picture?.Dispose();
        flying.Picture = null;
    }

    void Stop(Flying flying)
    {
        foreach (var timer in flying.Timers)
        {
            board.Timers.Cancel(timer);
        }
        flying.Timers.Clear();
    }
}
