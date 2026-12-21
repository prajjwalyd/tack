using Microsoft.UI.Dispatching;
using Tack.App.Pinboard.Motion;
using Tack.Core.Pinboard.Motion;
using Tack.Core.Reveal;

namespace Tack.App.Pinboard.Feedback;

/// <summary>
/// The short notice under the board ("Already pinned"...), also said aloud.
/// It eases in, stays up for its reading time, and fades out. A notice that
/// arrives while the board is tucked is held and shown once the next reveal
/// is at rest, unless it is older than two seconds by then; the tuck takes a
/// shown one away at once. UI thread only.
/// </summary>
sealed class NoticePill(BoardContext board) : BoardPart(board)
{
    /// <summary>Reading time for the words on it. Class D.</summary>
    const double ShowMs = 1800;

    /// <summary>Time to choose Undo, independent of animation speed. Class D.</summary>
    const double UndoShowMs = 5000;

    /// <summary>A held notice older than this at the reveal is dropped. Class C.</summary>
    const double StaleMs = 2000;

    const double InMs = 200;
    const double ReducedInMs = 120;
    const double OutMs = 240;

    NoticeLook? _look;
    (string Text, long At)? _held;
    DispatcherQueueTimer? _showTimer;
    DispatcherQueueTimer? _hideTimer;
    Playing? _motion;
    Action? _dismiss;
    Action? _undo;

    /// <summary>Offers five seconds to restore the cleared batch before recycling it.</summary>
    public void Cleared(int count, Action undo, Action dismiss)
    {
        if (!Board.State.Revealed)
        {
            dismiss();
            return;
        }
        _held = null;
        Show($"Cleared {count} {(count == 1 ? "item" : "items")}", undo, dismiss);
    }

    /// <summary>The pill is up with Undo on it.</summary>
    public bool OffersUndo => _undo is not null;

    /// <summary>Moves keyboard focus to the pill's Undo button, if Undo is offered.</summary>
    public bool FocusUndo() => _undo is not null && _look?.FocusUndo() == true;

    /// <summary>Undoes the clear the pill offers; false if it offers none.</summary>
    public bool TryUndo()
    {
        if (_undo is null)
        {
            return false;
        }
        Undo();
        return true;
    }

    void Dismiss()
    {
        var dismiss = _dismiss;
        _dismiss = null;
        _undo = null;
        Board.Geometry.SetNoticeInteractive(false);
        dismiss?.Invoke();
    }

    void Undo()
    {
        var undo = _undo;
        _dismiss = null;
        _undo = null;
        Tucking();
        undo?.Invoke();
    }

    /// <summary>The words on the pill now, or null when it is not up.</summary>
    public string? Showing { get; private set; }

    public override void Notice(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }
        if (!Board.State.Revealed || _undo is not null)
        {
            _held = (text, Environment.TickCount64);
            return;
        }
        Show(text);
    }

    public override void Revealed(RevealReason reason, bool wasRevealed)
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
        Board.Timers.Cancel(_showTimer);
        _showTimer = Board.Timers.Later(Board.Clock.RestMs(Board.State.Reduced), () =>
        {
            _showTimer = null;
            Show(held.Text);
        });
    }

    /// <summary>The tuck: away at once, and nothing held.</summary>
    public override void Tucking()
    {
        Dismiss();
        _held = null;
        Board.Timers.Cancel(_showTimer);
        Board.Timers.Cancel(_hideTimer);
        (_showTimer, _hideTimer) = (null, null);
        _motion?.Cancel();
        _motion = null;
        if (_look?.UndoFocused == true)
        {
            Board.Parts.Keyboard.ReturnFocus();
        }
        _look?.Hide();
        Showing = null;
    }

    public override void ReducedChanged()
    {
        if (!Board.State.Reduced || _look is null || Showing is null)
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
        _look.StopCountdown();
        Board.Keyframer.Set(_look.Visual, Channel.Opacity, 1);
        Board.Keyframer.Set(_look.Visual, Channel.Y, 0);
        Board.Keyframer.Set(_look.Visual, Channel.Scale, 1);
    }

    public override void ThemeChanged() => _look?.ApplyTheme();

    void Show(string text, Action? undo = null, Action? dismiss = null)
    {
        Dismiss();
        _undo = undo;
        _dismiss = dismiss;
        Board.Geometry.SetNoticeInteractive(undo is not null);
        Board.Parts.Announcer.Say(undo is null ? text : $"{text}. Undo available.");
        Board.Timers.Cancel(_showTimer);
        _showTimer = null;
        var look = Look();
        Board.Timers.Cancel(_hideTimer);
        _motion?.Cancel();
        look.Show(text, undo is null ? null : Undo);
        Showing = text;
        if (undo is not null)
        {
            Board.Parts.Keyboard.FocusForUndo();
            look.Countdown(Board.Keyframer, UndoShowMs, Board.State.Reduced);
        }
        if (Board.State.Reduced)
        {
            Board.Keyframer.Set(look.Visual, Channel.Opacity, 1);
            Board.Keyframer.Set(look.Visual, Channel.Y, 0);
            Board.Keyframer.Set(look.Visual, Channel.Scale, 1);
        }
        else
        {
            _motion = Board.Keyframer.Play(In(), look.Visual);
        }
        _hideTimer = Board.Timers.Later(MotionClock.Fixed(undo is null ? ShowMs : UndoShowMs, "reading time for the text on it"), () =>
        {
            _hideTimer = null;
            void Finish()
            {
                _motion = null;
                if (look.UndoFocused)
                {
                    Board.Parts.Keyboard.ReturnFocus();
                }
                look.Hide();
                Showing = null;
                Dismiss();
            }
            if (Board.State.Reduced)
            {
                Finish();
            }
            else
            {
                _motion = Board.Keyframer.Play(Out(), look.Visual, Finish);
            }
        });
    }

    /// <summary>Eases in from a little higher and smaller; under reduced motion, only fades in.</summary>
    SampledMotion In()
    {
        var reduced = Board.State.Reduced;
        var timeline = new Timeline(Board.Clock.Scaled(reduced ? ReducedInMs : InMs), easing: CubicBezier.QuickOut, fill: Fill.Forwards);
        return reduced
            ? timeline.Key(0, new Pose { Opacity = 0 }).Key(1, new Pose { Opacity = 1 }).Sample()
            : timeline.Key(0, new Pose { Opacity = 0, Y = -4, Scale = 0.98 }).Key(1, Pose.None with { Opacity = 1 }).Sample();
    }

    SampledMotion Out() =>
        new Timeline(Board.Clock.Scaled(OutMs), easing: CubicBezier.EaseIn, fill: Fill.Forwards)
            .Key(0, new Pose { Opacity = 1 })
            .Key(1, new Pose { Opacity = 0 })
            .Sample();

    /// <summary>The pill, made at the first notice.</summary>
    NoticeLook Look()
    {
        if (_look is null)
        {
            _look = new NoticeLook(Board.Theme, Board.Layers.Overlay);
            UndoKeys.Wire(Board, this, _look);
        }
        return _look;
    }
}
