using System.Diagnostics;
using Tack.Board.Motion;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Motion;

namespace Tack.Board.Row;

/// <summary>
/// Scrolling a row wider than the board, with the XAML board's feel
/// (<see cref="ScrollModel"/>: the wheel and the touchpad each with their
/// exponential approach, notches stacking on the target), but played by the
/// compositor: each change starts one glide of the track from where it shows
/// to where it heads, along the model's own curve (<see cref="ApproachEasing"/>),
/// so no frame callback runs in Tack. Where the row shows is worked out from
/// the time when asked. The edge fades turn on as a glide leaves an end and
/// off as it comes within half a pixel of one, as the XAML board's frames
/// saw it: the compositor waits for that. UI thread only.
/// </summary>
sealed class RowScroller(PrintRow row, MotionClock clock)
{
    readonly ScrollModel _model = new(clock);
    BoardFrame? _frame;
    Playing? _glide;
    long _at;

    /// <summary>A glide was announced and its end not yet: the compositor's end says so, not the clock.</summary>
    bool _gliding;

    /// <summary>A glide starts (true) or the row comes to rest (false): hover waits for it to settle.</summary>
    public event Action<bool>? MovingChanged;

    /// <summary>A glide heads for this scroll position: the prints near its way need their visuals.</summary>
    public event Action<double>? Heading;

    /// <summary>Where the row shows now, logical px from its start.</summary>
    public double Position
    {
        get
        {
            Catch();
            return _model.Position;
        }
    }

    /// <summary>The row is gliding.</summary>
    public bool Moving
    {
        get
        {
            Catch();
            return _model.Moving;
        }
    }

    /// <summary>
    /// The glide under way, for what rides the row's scroll (a print held under
    /// the pointer): where it heads, how long it has left, and the rest of its
    /// curve, which is an approach of its own; null while the row is at rest.
    /// </summary>
    public (double Target, double Ms, Easing Easing)? Glide
    {
        get
        {
            Catch();
            var ms = _model.SettleMs;
            return ms > 0 ? (_model.Target, ms, new ApproachEasing(ms, _model.TauMs)) : null;
        }
    }

    /// <summary>The frame whose track it moves, or none; a new frame shows the row where it is, at once.</summary>
    public void Attach(BoardFrame? frame)
    {
        _frame = frame;
        _glide = null;
        Change(() => _model.Halt());
    }

    /// <summary>The row was laid out again: a shorter row scrolled past its end glides back (<paramref name="glide"/>) or jumps.</summary>
    public void Relayout(bool glide) => Change(() => _model.SetExtent(row.Current.ScrollExtent, glide));

    /// <summary>Puts the row where it rests for the next reveal: its start, or the first print that is not kept.</summary>
    public void Rest() => Change(() =>
    {
        _model.SetExtent(row.Current.ScrollExtent, glide: false);
        _model.ScrollTo(row.Current.RestScroll(), instant: true);
    });

    /// <summary>
    /// Brings <paramref name="item"/> into view, gliding there (at once when
    /// <paramref name="instant"/>): true if the row had to move more than a pixel.
    /// </summary>
    public bool Show(Prints.PrintItem item, bool instant)
    {
        var index = row.IndexOf(item);
        if (index < 0 || index >= row.Current.Count)
        {
            return false;
        }
        var from = _model.Target;
        var to = row.Current.ScrollToShow(index, from);
        if (Math.Abs(to - from) <= 1)
        {
            return false;
        }
        Change(() => _model.ScrollTo(to, instant));
        return true;
    }

    /// <summary>Glides on <paramref name="by"/> px past where it heads (a print carried to a side); false if it is at that end already.</summary>
    public bool Nudge(double by)
    {
        var to = row.Current.Clamp(_model.Target + by);
        if (Math.Abs(to - _model.Target) < 1)
        {
            return false;
        }
        Change(() => _model.ScrollTo(to, instant: false));
        return true;
    }

    /// <summary>Stops dead where it shows (the tuck).</summary>
    public void Halt() => Change(_model.Halt);

    /// <summary>Shows the row from <paramref name="position"/> at once (within its extent): where Undo puts it back.</summary>
    public void ScrollTo(double position) => Change(() =>
    {
        _model.SetExtent(row.Current.ScrollExtent, glide: false);
        _model.ScrollTo(position, instant: true);
    });

    /// <summary>A wheel or touchpad step; false if the row does not scroll (it fits, or the board is not down).</summary>
    public bool Wheel(WheelTurn turn, bool revealed, bool reduced)
    {
        var taken = false;
        Change(() => taken = _model.Wheel(turn, revealed, reduced));
        return taken;
    }

    void Change(Action change)
    {
        Catch();
        change();
        _at = Stopwatch.GetTimestamp();
        Apply();
        if (_gliding != _model.Moving)
        {
            _gliding = _model.Moving;
            MovingChanged?.Invoke(_gliding);
        }
    }

    /// <summary>Starts the glide to where the row heads, or puts the track where it shows; the fades follow.</summary>
    void Apply()
    {
        row.Scroll = _model.Target;
        if (_frame is not { } frame)
        {
            return;
        }
        var track = frame.Scene.Track;
        if (!_model.Moving)
        {
            _glide?.Cancel();
            _glide = null;
            frame.Keyframer.Set(track, Channel.X, -_model.Position);
            frame.Fades(_model.Overflows, _model.Edges);
            return;
        }
        Heading?.Invoke(_model.Target);
        frame.Fades(_model.Overflows, _model.EdgesAt(_model.Target), _model.EdgesMs);
        var ms = _model.SettleMs;
        _glide = frame.Keyframer.Transition(track, Channel.X, -_model.Target, ms, new ApproachEasing(ms, _model.TauMs), done: Settled);
    }

    /// <summary>The compositor finished the glide: the model is there too, however late this is heard.</summary>
    void Settled()
    {
        _glide = null;
        if (!_gliding)
        {
            return;
        }
        _gliding = false;
        _model.Advance(_model.SettleMs + 1);
        _at = Stopwatch.GetTimestamp();
        row.Scroll = _model.Position;
        _frame?.Fades(_model.Overflows, _model.Edges);
        MovingChanged?.Invoke(false);
    }

    /// <summary>Brings the model up to now: where the compositor shows the glide.</summary>
    void Catch()
    {
        if (!_model.Moving)
        {
            return;
        }
        var now = Stopwatch.GetTimestamp();
        _model.Advance(Stopwatch.GetElapsedTime(_at, now).TotalMilliseconds);
        _at = now;
        if (!_model.Moving)
        {
            // Done by the clock; the compositor's own end is on its way and changes nothing.
            row.Scroll = _model.Position;
        }
    }
}
