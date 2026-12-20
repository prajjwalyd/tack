using Tack.Core.Diagnostics;
using Tack.Core.Geometry;
using Tack.Core.Reveal;
using Tack.Core.Settings;
using Tack.Core.Threading;
using Tack.Services.Pinboard;
using Tack.Windows.Display;
using Tack.Windows.Edge;
using Tack.Windows.Snips;

namespace Tack.Services;

/// <summary>
/// Bringing the board down and tucking it away: the shared view changes under
/// the app's lock, and the window follows on the UI thread. A request from
/// another thread is posted there, and each one checks the view's generation
/// first, so one overtaken by a later reveal or tuck does nothing. The board
/// hears of each through the feed, raised from the UI thread once the window
/// is in place, so the board's events keep the order of the window's moves.
/// </summary>
public sealed class Reveal
{
    readonly AppState _state;
    readonly IUiQueue _ui;
    readonly IBoardHost _board;
    readonly BoardFeed _feed;
    readonly Action _catchUp;
    readonly FullScreenCheck _fullScreen;
    EdgePoller? _poller;

    /// <param name="catchUp">What may have changed while the board was away, looked at once it is down; on the thread pool.</param>
    public Reveal(AppState state, IUiQueue ui, IBoardHost board, BoardFeed feed, Action catchUp)
    {
        (_state, _ui, _board, _feed, _catchUp) = (state, ui, board, feed, catchUp);
        _fullScreen = new FullScreenCheck(state);
        Focus = new BoardFocus(() => board.KeyboardWindow);
    }

    /// <summary>The board's size setting as a scale: what <see cref="Placement.Scale"/> multiplies the monitor's by.</summary>
    public double BoardScale
    {
        get
        {
            lock (_state.Gate)
            {
                return BoardSizes.Scale(_state.Settings.BoardSize);
            }
        }
    }

    /// <summary>The keyboard: a shortcut reveal or clear takes it; every tuck gives it back.</summary>
    public BoardFocus Focus { get; }

    /// <summary>The edge poller, woken on each reveal and tuck: it looks at the board only when told.</summary>
    public void Attach(EdgePoller poller) => _poller = poller;

    /// <summary>The show-or-hide shortcut or a click on the tray icon: down if it is up, up if it is down.</summary>
    public void Toggle(RevealReason reason)
    {
        bool shown;
        lock (_state.Gate)
        {
            shown = _state.View.Shown;
        }
        if (shown)
        {
            Tuck();
        }
        else
        {
            Show(reason);
        }
    }

    /// <summary>
    /// Something the edge poller decides by changed: edge reveal came on or
    /// off, the pointer left the board, or something that held the board down
    /// let go (its menu closed, the tip closed). It looks again.
    /// </summary>
    public void WakePoller() => _poller?.Wake();

    /// <summary>
    /// The board says the pointer came onto it: it was visited, so from now on
    /// leaving it tucks it like any reveal, and the way from the edge no
    /// longer counts. The poller looks again.
    /// </summary>
    public void Visited()
    {
        lock (_state.Gate)
        {
            _state.View.Visit();
        }
        _poller?.Wake();
    }

    /// <summary>
    /// Whether a new print or a notice may bring the board down now: nothing
    /// full screen holds it back. May take up to a second; off the UI thread.
    /// </summary>
    public async Task<bool> MayRevealNewAsync() => !await _fullScreen.HoldsBackAsync().ConfigureAwait(false);

    /// <summary>
    /// A new print is up: the board peeks out to show it, unless something is
    /// full screen. Finishes once the reveal is on its way (see
    /// <see cref="Prints.AnnounceLater"/>); off the UI thread.
    /// </summary>
    public async Task ForNewAsync()
    {
        if (await MayRevealNewAsync().ConfigureAwait(false))
        {
            Show(RevealReason.New, Placement.UnderPointer(BoardScale), Speed().Peek());
        }
        // Otherwise the print is pinned all the same, and shows at the next reveal.
    }

    /// <summary>
    /// A new capture: the board comes down at <paramref name="place"/>, where
    /// it was taken, and the capture flies in from there, or pins on and stays
    /// in view as long as a screenshot does with the flight off.
    /// </summary>
    public void ForCapture(Placement place)
    {
        TackSettings settings;
        lock (_state.Gate)
        {
            settings = _state.Settings;
        }
        Show(RevealReason.New, place, settings.Flight ? settings.Reveal.FlightPeek() : settings.Reveal.Peek());
    }

    /// <summary>A notice is to be shown: the board comes down briefly under the pointer (the full-screen check is the caller's).</summary>
    public void ForNotice() => Show(RevealReason.New, Placement.UnderPointer(BoardScale), Speed().NoticePeek());

    /// <summary>Brings the board down on the monitor under the pointer, from any thread.</summary>
    public void Show(RevealReason reason) => Show(reason, Placement.UnderPointer(BoardScale), TimeSpan.Zero);

    /// <summary>
    /// The pointer rested on <paramref name="strip"/> of the top edge (screen
    /// px): the board comes down on that monitor, and stays down while the
    /// pointer is on its way from there to the board (<see cref="EdgeApproach"/>).
    /// </summary>
    public void FromEdge(Rect strip)
    {
        var place = Placement.At(strip.X, strip.Y, BoardScale);
        Show(RevealReason.Edge, place with { Approach = EdgeApproach.Of(strip, place.Position, place.Size, place.Scale), Strip = strip }, TimeSpan.Zero);
    }

    /// <summary>
    /// Brings the board down at <paramref name="place"/>, with no full-screen check.
    /// For a new print, <paramref name="peek"/> is how long it stays down on its own.
    /// A board already down on another monitor moves to <paramref name="place"/>.
    /// </summary>
    public void Show(RevealReason reason, Placement place, TimeSpan peek)
    {
        ulong generation;
        double motion;
        lock (_state.Gate)
        {
            var view = _state.View;
            motion = _state.Settings.Reveal.MotionScale();
            // Explicit requests always win; the edge does not interrupt a full-screen app.
            if (reason == RevealReason.Edge && view.Fullscreen)
            {
                return;
            }
            if (reason is RevealReason.Hotkey or RevealReason.Tray)
            {
                view.StayOpen = true;
            }
            else if (reason == RevealReason.New && EdgePoller.Now + peek is var until && (view.PeekUntil ?? TimeSpan.Zero) < until)
            {
                // Never cuts short a longer peek already running.
                view.PeekUntil = until;
            }
            if (view.Shown)
            {
                if (reason == RevealReason.New && (view.WindowPos != place.Position || view.WindowSize != place.Size))
                {
                    MoveTo(view, place);
                    // Moved from under the pointer, perhaps.
                    _poller?.Wake();
                }
                return;
            }
            view.Shown = true;
            view.Generation++;
            view.Reason = reason;
            Place(view, place);
            generation = view.Generation;
        }
        DevTrace.Write($"reveal: {reason}, generation {generation}");
        _poller?.Wake();
        _ui.Post(() =>
        {
            if (!Current(generation))
            {
                return;
            }
            _board.ShowAt(place);
            _feed.RaiseRevealed(reason, motion);
            // After the reveal is told, so prints that aged out meanwhile fall from a board that is down.
            Background.Run("catching up", _catchUp);
        });
    }

    /// <summary>
    /// Sends the board up; it hides its windows itself once it has folded. Any
    /// tuck ends the Settings hold: it is the user's own say or a full-screen app's.
    /// </summary>
    public void Tuck()
    {
        ulong generation;
        lock (_state.Gate)
        {
            if (_state.View.Tuck() is not { } tucked)
            {
                return;
            }
            generation = tucked;
        }
        DevTrace.Write($"reveal: tuck, generation {generation}");
        // The strips come back for the edge.
        _poller?.Wake();
        _ui.Post(() =>
        {
            Focus.GiveBack();
            _feed.RaiseTucking();
        });
    }

    /// <summary>
    /// Settings holds the board down while it has the keyboard focus, so a change
    /// shows live; holding brings a tucked board down unless something is full screen.
    /// Letting go, the poller looks again.
    /// </summary>
    public void HoldForSettings(bool on)
    {
        lock (_state.Gate)
        {
            if (!_state.View.HoldForSettings(on))
            {
                _poller?.Wake();
                return;
            }
        }
        if (Monitors.FullScreenAppInFront() && !SnippingTool.InFront())
        {
            DevTrace.Write("reveal: something is full screen, so Settings does not hold the board");
            lock (_state.Gate)
            {
                _state.View.SettingsHeld = false;
            }
            return;
        }
        Show(RevealReason.Settings);
    }

    /// <summary>
    /// The board's size changed: a board that is down is drawn again at the new
    /// size where it is, at once, so Settings shows it live; a tucked one comes
    /// down at it next time.
    /// </summary>
    public void Resize()
    {
        Placement place;
        ulong generation;
        lock (_state.Gate)
        {
            var view = _state.View;
            if (!view.Shown)
            {
                return;
            }
            var size = BoardSizes.Scale(_state.Settings.BoardSize);
            place = Placement.At(view.WindowPos.X, view.WindowPos.Y, size) with { Approach = view.Approach, Strip = view.Strip };
            generation = view.Generation;
        }
        _ui.Post(() =>
        {
            if (Current(generation))
            {
                _board.MoveTo(place);
            }
        });
    }

    /// <summary>Down on another monitor than a new print's: the board moves there, as it is.</summary>
    void MoveTo(View view, Placement place)
    {
        Place(view, place);
        var generation = view.Generation;
        _ui.Post(() =>
        {
            if (Current(generation))
            {
                _board.MoveTo(place);
            }
        });
    }

    static void Place(View view, Placement place)
    {
        view.Entered = false;
        view.WindowPos = place.Position;
        view.WindowSize = place.Size;
        (view.Approach, view.Strip) = (place.Approach, place.Strip);
    }

    bool Current(ulong generation)
    {
        lock (_state.Gate)
        {
            return _state.View.Generation == generation;
        }
    }

    RevealSpeed Speed()
    {
        lock (_state.Gate)
        {
            return _state.Settings.Reveal;
        }
    }
}
