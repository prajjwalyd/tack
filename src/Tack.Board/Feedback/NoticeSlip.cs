using Tack.Board.Motion;
using Tack.Core.Pinboard.Motion;
using Tack.Core.Pinboard.Words;
using Tack.Core.Threading;

namespace Tack.Board.Feedback;

/// <summary>
/// The short notice under the board ("Already pinned"...), a paper slip
/// pinned to its bottom edge (<see cref="NoticeLook"/>), also said aloud: it
/// eases in, stays up for its reading time, and fades out (it only fades
/// under reduced motion). While the tip shows, the slip hangs under it,
/// never over it. A notice that arrives while the board is tucked is held
/// and shown once the next reveal is at rest, unless it is older than two
/// seconds by then; one that arrives before the board can draw waits for
/// its devices; the tuck takes a shown one away at once. After a clear it
/// offers Undo for five seconds, its line counting them down
/// (<see cref="Offer"/>); other notices wait meanwhile, and the board takes
/// the pointer down to it. Undo pressed, it goes as any other. When it goes
/// without Undo, by its time or a tuck, the clear is let go (<c>dismiss</c>).
/// UI thread only.
/// </summary>
/// <param name="tip">The one-time tip: the slip hangs under it while it shows.</param>
sealed class NoticeSlip(BoardContext board, Announcer announcer, TipSlip tip)
{
    /// <summary>The slip hangs this far over the board's bottom edge, as the tip does.</summary>
    const double Overlap = 12;

    /// <summary>Room between the tip's foot and a slip hung under it.</summary>
    const double UnderTip = 8;

    /// <summary>Reading time for the words on it. Class D.</summary>
    const double ShowMs = 1800;

    /// <summary>Time to choose Undo, independent of animation speed. Class D.</summary>
    const double UndoShowMs = 5000;

    /// <summary>A held notice older than this at the reveal is dropped. Class C.</summary>
    const double StaleMs = 2000;

    NoticeLook? _look;
    (string Text, long At)? _held;
    (string Text, Action? Undo, Action? Dismiss)? _waiting;
    IUiTimer? _showTimer;
    IUiTimer? _hideTimer;
    Playing? _motion;
    Action? _undo;
    Action? _dismiss;
    double _clearedWidth;

    /// <summary>The words on the slip now, or null when it is not up.</summary>
    public string? Showing { get; private set; }

    /// <summary>The slip offers Undo.</summary>
    public bool OffersUndo => _undo is not null;

    /// <summary>Undo on the window, logical px, while it shows on the slip.</summary>
    public Core.Geometry.LogicalRect? UndoRect => _undo is null ? null : _look?.UndoRect;

    /// <summary>Undo came or went: the keyboard and the screen readers follow.</summary>
    public event Action? UndoChanged;

    public void Notice(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }
        if (!board.Revealed || _undo is not null)
        {
            _held = (text, Environment.TickCount64);
            return;
        }
        Show(text);
    }

    /// <summary>
    /// A clear of <paramref name="count"/> prints from a board
    /// <paramref name="width"/> wide: the slip offers <paramref name="undo"/>
    /// for five seconds, then calls <paramref name="dismiss"/>. While the
    /// board is up nothing can be undone, so the clear is let go at once.
    /// </summary>
    public void Offer(int count, double width, Action undo, Action dismiss)
    {
        if (!board.Revealed)
        {
            dismiss();
            return;
        }
        _held = null;
        _clearedWidth = width;
        Show(ClearLabels.Shown, undo, dismiss, ClearLabels.Said(count));
    }

    /// <summary>Undoes the clear the slip offers at once, Undo gone with it, while the slip fades out as ever; false if it offers none.</summary>
    public bool TryUndo()
    {
        if (_undo is not { } undo)
        {
            return false;
        }
        (_undo, _dismiss, _held) = (null, null, null);
        Dismiss();
        SetUndoPointer(false, false);
        Fade();
        undo();
        return true;
    }

    /// <summary>Undo is under the pointer (<paramref name="over"/>) and held down by it (<paramref name="pressed"/>), or not.</summary>
    public void SetUndoPointer(bool over, bool pressed) => _look?.Undo.Point(over && _undo is not null, pressed);

    /// <summary>The keyboard is on Undo, ringed, or not.</summary>
    public void SetUndoFocused(bool on) => _look?.Undo.Focus(on && _undo is not null);

    /// <summary>The board comes down (or was down): a notice held while it was tucked shows once it is at rest.</summary>
    public void Revealed(bool wasRevealed)
    {
        if (_held is not { } held)
        {
            return;
        }
        _held = null;
        if (Environment.TickCount64 - held.At > MotionClock.Fixed(StaleMs, "how old a held notice may be is staleness, not motion"))
        {
            return;
        }
        if (wasRevealed)
        {
            Show(held.Text);
            return;
        }
        board.Timers.Cancel(_showTimer);
        _showTimer = board.Timers.Later(board.Clock.RestMs(board.Reduced), () =>
        {
            _showTimer = null;
            Show(held.Text);
        });
    }

    /// <summary>The devices are ready: a notice waiting for them shows.</summary>
    public void DevicesReady()
    {
        if (_waiting is { } waiting)
        {
            _waiting = null;
            Show(waiting.Text, waiting.Undo, waiting.Dismiss);
        }
    }

    /// <summary>The tuck: away at once, and nothing held; a clear still offered is let go.</summary>
    public void Tucking()
    {
        Dismiss();
        if (_waiting?.Dismiss is { } waiting)
        {
            waiting();
        }
        (_held, _waiting) = (null, null);
        board.Timers.Cancel(_showTimer);
        board.Timers.Cancel(_hideTimer);
        (_showTimer, _hideTimer) = (null, null);
        _motion?.Cancel();
        _motion = null;
        Hide();
    }

    /// <summary>Less motion was asked for: a slip going out is gone, one coming in or up is simply there, its line full.</summary>
    public void ReducedChanged()
    {
        if (!board.Reduced || _look is null || Showing is null || board.Frame is not { } frame)
        {
            return;
        }
        if (_hideTimer is null)
        {
            Tucking();
            return;
        }
        _motion?.Cancel();
        _motion = null;
        frame.Keyframer.Set(_look.Countdown, Channel.ScaleX, 1);
        frame.Keyframer.Set(_look.Visual, Channel.Opacity, 1);
        frame.Keyframer.Set(_look.Visual, Channel.Y, 0);
        frame.Keyframer.Set(_look.Visual, Channel.Scale, 1);
    }

    /// <summary>The frame is let go of: the slip goes with it.</summary>
    public void Release()
    {
        Tucking();
        _look = null;
    }

    void Show(string text, Action? undo = null, Action? dismiss = null, string? said = null)
    {
        Dismiss();
        announcer.Say(said ?? text);
        if (board.Frame is not { } frame || board.Painting() is not { } painting)
        {
            _waiting = (text, undo, dismiss);
            return;
        }
        if (_look is null)
        {
            _look = new NoticeLook(frame.Compositor, frame.Keyframer);
            frame.Scene.Overlay.Children.InsertAtTop(_look.Visual);
        }
        var look = _look;
        board.Timers.Cancel(_showTimer);
        board.Timers.Cancel(_hideTimer);
        _showTimer = null;
        _motion?.Cancel();
        (_undo, _dismiss) = (undo, dismiss);
        look.Show(text, frame.Place.LogicalWidth, Top, painting, undo is not null);
        frame.NoticeFoot = look.Foot;
        SetUndoPointer(false, false);
        Showing = text;
        if (undo is not null)
        {
            Hold(frame, true);
            // The line counts Undo's time down; under reduced motion it stays full.
            frame.Keyframer.Set(look.Countdown, Channel.ScaleX, 1);
            if (!board.Reduced)
            {
                frame.Keyframer.Play(NoticeMotions.Countdown(UndoShowMs).Sample(), look.Countdown);
            }
        }
        _motion = frame.Keyframer.Play(NoticeMotions.In(board.Clock, board.Reduced).Sample(), look.Visual);
        var stay = undo is null ? ShowMs : UndoShowMs;
        _hideTimer = board.Timers.Later(MotionClock.Fixed(stay, "reading time for the text on it"), Fade);
    }

    /// <summary>The slip fades out and is gone, and a clear it still offers is let go; one already on its way out goes on.</summary>
    void Fade()
    {
        if (_hideTimer is null || _look is not { } look || board.Keyframer is not { } keyframer)
        {
            return;
        }
        board.Timers.Cancel(_hideTimer);
        _hideTimer = null;
        _motion = keyframer.Play(NoticeMotions.Out(board.Clock, board.Reduced).Sample(), look.Visual, () =>
        {
            _motion = null;
            Hide();
            Dismiss();
        });
    }

    /// <summary>Where the slip's top hangs: over the board's bottom edge, or under the tip while it shows.</summary>
    double Top => tip.Foot is { } foot ? foot + UnderTip : Core.Pinboard.BoardMetrics.BoardHeight - Overlap;

    /// <summary>The tip came or went: a slip up hangs where it now should, and Undo is where it now is.</summary>
    public void Rehang()
    {
        if (_look is not { } look || Showing is null || board.Frame is not { } frame)
        {
            return;
        }
        look.Move(Top);
        frame.NoticeFoot = look.Foot;
        if (_undo is not null)
        {
            board.Input.Laid(frame);
            UndoChanged?.Invoke();
        }
    }

    void Hide()
    {
        _look?.Hide();
        Showing = null;
        board.Frame?.NoticeFoot = null;
    }

    /// <summary>A clear still offered is let go: its prints' files may now be recycled.</summary>
    void Dismiss()
    {
        var dismiss = _dismiss;
        (_undo, _dismiss) = (null, null);
        if (board.Frame is { UndoWidth: not null } frame)
        {
            Hold(frame, false);
        }
        dismiss?.Invoke();
    }

    /// <summary>The board takes the pointer down to the slip while Undo is offered, and the app hears where and keeps it down.</summary>
    void Hold(BoardFrame frame, bool on)
    {
        frame.UndoWidth = on ? Math.Max(_clearedWidth, frame.Width) : null;
        board.Input.Laid(frame);
        board.Actions.OfferingUndo(on);
        UndoChanged?.Invoke();
    }
}
