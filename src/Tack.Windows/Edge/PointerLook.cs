using Tack.Core.Diagnostics;
using Tack.Core.Geometry;
using Tack.Core.Reveal;
using Tack.Core.Settings;
using Tack.Windows.Display;
using Tack.Windows.Input;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace Tack.Windows.Edge;

/// <summary>
/// One look at the pointer, and what the poller remembers between looks. Runs
/// on the poller's thread only.
/// </summary>
internal sealed class PointerLook(
    Lock gate,
    View view,
    Func<TackSettings> settings,
    Func<bool> snippingToolInFront,
    EdgeStrips? strips)
{
    /// <summary>When the board that is down goes up.</summary>
    readonly ShownWatch _shown = new();

    /// <summary>Another app's window came to the front since the last look.</summary>
    bool _foreground;

    /// <summary>A full-screen app was asked about since the pointer reached the edge.</summary>
    bool _asked;

    /// <summary>Looks in a row that could not read the pointer.</summary>
    uint _unreadable;

    /// <summary>What the strips said. Null strips (they could not be made) mean the tucked poller looks slowly.</summary>
    public EdgeWatch Edge { get; } = new();

    /// <summary>What woke the poller: the strips' word on the edge, or another window come to the front.</summary>
    public void Hear(EdgeEvent edgeEvent, TimeSpan now)
    {
        if (edgeEvent == EdgeEvent.Foreground)
        {
            _foreground = true;
            return;
        }
        Edge.Hear(edgeEvent, now);
    }

    /// <summary>One look at the pointer at <paramref name="now"/>, on the monotonic clock.</summary>
    public Decision Tick(TimeSpan now)
    {
        bool shown, edgeReveal;
        lock (gate)
        {
            (shown, edgeReveal) = (view.Shown, settings().EdgeReveal);
        }
        var foreground = _foreground;
        _foreground = false;
        // The strips are there for a tucked board and edge reveal on, no more.
        if (strips != null)
        {
            strips.Enabled = !shown && edgeReveal;
            Edge.Listen(strips.Enabled);
        }
        if (shown)
        {
            return Shown(now, foreground);
        }
        _shown.Forget();
        if (!edgeReveal)
        {
            Forget();
            return Decision.Park;
        }

        if (Pointer.Position() is not { } point)
        {
            // Not (0, 0), which would read as the top edge.
            Forget();
            if (strips != null)
            {
                // The strips say when it is back.
                return Decision.Park;
            }
            _unreadable = _unreadable == uint.MaxValue ? _unreadable : _unreadable + 1;
            return Decision.After(
                _unreadable <= EdgeTiming.UnreadableRetries ? EdgeTiming.PollUnreadable : EdgeTiming.PollUnreadableSlow);
        }
        _unreadable = 0;
        var free = !Pointer.KeyDown(VIRTUAL_KEY.VK_LBUTTON) && !Pointer.KeyDown(VIRTUAL_KEY.VK_RBUTTON);
        var zone = EdgeZone.At(point.X, point.Y);
        var fullScreen = AskFullScreen(zone.Contains(point.X, point.Y), foreground);
        lock (gate)
        {
            if (view.Shown)
            {
                // Came down meanwhile: looked at as a board that is down.
                return Decision.After(TimeSpan.Zero);
            }
            Take(fullScreen);
            return Tucked(now, point, free, zone, settings());
        }
    }

    /// <summary>
    /// One look at a board that is down. Nothing polls it: it is looked at when
    /// something happened (the board says the pointer left, another window
    /// came to the front, a hold let go, a reveal) and at the time the last
    /// look named. Full screen is asked each time. A pointer that cannot be
    /// read (another desktop has the input) counts as off the board.
    /// </summary>
    Decision Shown(TimeSpan now, bool foreground)
    {
        Edge.Reset();
        var point = Pointer.Position();
        // Not on the taskbar: a click on the tray icon toggles the board itself
        // when the button comes up, and tucking here on the way down would make
        // it bounce straight back. Not under the lock: WindowFromPoint may send
        // the window under the pointer a message and wait for its answer.
        var clicked = foreground && point is { } at
            && (Pointer.KeyDown(VIRTUAL_KEY.VK_LBUTTON) || Pointer.KeyDown(VIRTUAL_KEY.VK_RBUTTON))
            && !Pointer.OnTaskbar(at.X, at.Y);
        var fullScreen = Monitors.FullScreenAppInFront();
        (bool, bool) asked = (fullScreen, fullScreen && snippingToolInFront());
        lock (gate)
        {
            if (!view.Shown)
            {
                return Decision.After(TimeSpan.Zero);
            }
            Take(asked);
            var onBoard = point is { } p && view.Hit(p.X, p.Y);
            if (_shown.TuckAt(view, now, onBoard, clicked, settings().Reveal.LeaveDelay()) is not { } tuck)
            {
                return Decision.Park;
            }
            if (tuck > now)
            {
                return Decision.After(tuck - now);
            }
            DevTrace.Write($"tuck: {(ShownWatch.FullScreenTucks(view) ? "full screen" : clicked ? "a click outside" : "the pointer left")}");
            return new Decision(EdgeAction.Tuck, null);
        }
    }

    /// <summary>
    /// Whether a full-screen app is in front, and it is Snipping Tool's own
    /// overlay; null when not asked this time. Asked when the pointer reaches
    /// the edge, where it would reveal, and again whenever another window
    /// comes to the front while it is there.
    /// </summary>
    (bool FullScreen, bool Snipping)? AskFullScreen(bool atEdge, bool foreground)
    {
        if (!atEdge)
        {
            // So the edge asks at once when the pointer gets there.
            _asked = false;
            return null;
        }
        if (_asked && !foreground)
        {
            return null;
        }
        _asked = true;
        var fullScreen = Monitors.FullScreenAppInFront();
        return (fullScreen, fullScreen && snippingToolInFront());
    }

    /// <summary>Keeps what was asked in the view; under the lock.</summary>
    void Take((bool FullScreen, bool Snipping)? asked)
    {
        if (asked is { } f)
        {
            view.Fullscreen = f.FullScreen;
            view.Snipping = f.Snipping;
        }
    }

    Decision Tucked(TimeSpan now, (int X, int Y) point, bool free, Rect zone, TackSettings current)
    {
        var dwell = current.Reveal.Dwell();
        var atTop = zone.Contains(point.X, point.Y);
        if (!atTop)
        {
            view.EdgeArmed = true;
        }
        var action = EdgeAction.None;
        if (!current.EdgeReveal || !atTop || !view.EdgeArmed || view.Fullscreen)
        {
            Edge.Reset();
        }
        else if (Edge.Rested(now, point, free, dwell) is Rest.Edge or Rest.Drag)
        {
            action = EdgeAction.Reveal;
        }
        if (action == EdgeAction.Reveal)
        {
            return new Decision(action, EdgeTiming.Poll);
        }
        var next = Edge.NextLook(now, dwell, view.EdgeArmed, view.Fullscreen);
        return new Decision(action, EdgeTiming.TuckedWait(strips != null, next));
    }

    /// <summary>Nothing is being watched: forget what a watch builds up.</summary>
    void Forget()
    {
        Edge.Reset();
        // Asked afresh when there is a reason to again.
        _asked = false;
    }
}
