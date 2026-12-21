using Tack.Board.Motion;
using Tack.Core.Pinboard.Motion;
using Tack.Core.Threading;

namespace Tack.Board.Feedback;

/// <summary>
/// The short notice under the board ("Already pinned"...), also said aloud,
/// as the XAML board's: it eases in, stays up for its reading time, and
/// fades out. A notice that arrives while the board is tucked is held and
/// shown once the next reveal is at rest, unless it is older than two seconds
/// by then; one that arrives before the board can draw waits for its devices;
/// the tuck takes a shown one away at once. UI thread only.
/// </summary>
sealed class NoticePill(BoardContext board, Announcer announcer)
{
    /// <summary>Reading time for the words on it. Class D.</summary>
    const double ShowMs = 1800;

    /// <summary>A held notice older than this at the reveal is dropped. Class C.</summary>
    const double StaleMs = 2000;

    const double InMs = 200;
    const double ReducedInMs = 120;
    const double OutMs = 240;

    NoticeLook? _look;
    (string Text, long At)? _held;
    string? _waiting;
    IUiTimer? _showTimer;
    IUiTimer? _hideTimer;
    Playing? _motion;

    /// <summary>The words on the pill now, or null when it is not up.</summary>
    public string? Showing { get; private set; }

    public void Notice(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }
        if (!board.Revealed)
        {
            _held = (text, Environment.TickCount64);
            return;
        }
        Show(text);
    }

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
        if (_waiting is { } text)
        {
            _waiting = null;
            Show(text);
        }
    }

    /// <summary>The tuck: away at once, and nothing held.</summary>
    public void Tucking()
    {
        (_held, _waiting) = (null, null);
        board.Timers.Cancel(_showTimer);
        board.Timers.Cancel(_hideTimer);
        (_showTimer, _hideTimer) = (null, null);
        _motion?.Cancel();
        _motion = null;
        _look?.Hide();
        Showing = null;
    }

    /// <summary>The frame is let go of: the pill goes with it.</summary>
    public void Release()
    {
        Tucking();
        _look = null;
    }

    void Show(string text)
    {
        announcer.Say(text);
        if (board.Frame is not { } frame || board.Painting() is not { } painting)
        {
            _waiting = text;
            return;
        }
        if (_look is null)
        {
            _look = new NoticeLook(frame.Compositor);
            frame.Scene.Overlay.Children.InsertAtTop(_look.Visual);
        }
        var look = _look;
        board.Timers.Cancel(_hideTimer);
        _motion?.Cancel();
        look.Show(text, frame.Place.LogicalWidth, painting);
        Showing = text;
        _motion = frame.Keyframer.Play(In(), look.Visual);
        _hideTimer = board.Timers.Later(MotionClock.Fixed(ShowMs, "reading time for the text on it"), () =>
        {
            _hideTimer = null;
            _motion = frame.Keyframer.Play(Out(), look.Visual, () =>
            {
                _motion = null;
                look.Hide();
                Showing = null;
            });
        });
    }

    /// <summary>Eases in from a little higher and smaller; under reduced motion, only fades in.</summary>
    SampledMotion In()
    {
        var reduced = board.Reduced;
        var timeline = new Timeline(board.Clock.Scaled(reduced ? ReducedInMs : InMs), easing: CubicBezier.QuickOut, fill: Fill.Forwards);
        return reduced
            ? timeline.Key(0, new Pose { Opacity = 0 }).Key(1, new Pose { Opacity = 1 }).Sample()
            : timeline.Key(0, new Pose { Opacity = 0, Y = -4, Scale = 0.98 }).Key(1, Pose.None with { Opacity = 1 }).Sample();
    }

    SampledMotion Out() =>
        new Timeline(board.Clock.Scaled(OutMs), easing: CubicBezier.EaseIn, fill: Fill.Forwards)
            .Key(0, new Pose { Opacity = 1 })
            .Key(1, new Pose { Opacity = 0 })
            .Sample();
}
