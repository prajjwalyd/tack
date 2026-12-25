using Tack.Board.Hosting;
using Tack.Board.Input;
using Tack.Board.Row;
using Tack.Core.Geometry;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Life;
using Tack.Core.Pinboard.Motion;
using Tack.Core.Reveal;
using Tack.Core.Threading;
using Tack.Services.Pinboard;

namespace Tack.Board;

/// <summary>
/// The board drawn with the OS's compositor, no XAML: it costs nothing until
/// it is revealed, comes down frame first while a worker makes its devices,
/// draws its prints when they are ready, folds up on a tuck, stays warm for
/// the grace period and then lets go of everything (<see cref="BoardLifecycle"/>).
/// It takes the pointer, the wheel and drops, and acts through
/// <see cref="IBoardActions"/>; it hears the app through <see cref="BoardFeed"/>,
/// and its parts move and answer (<see cref="BoardParts"/>). The window is
/// shown at a place by <see cref="Reveal"/>. UI thread only.
/// </summary>
public sealed class CompositionBoard : IDisposable
{
    readonly BoardOptions _options;
    readonly BoardContext _board;
    readonly BoardParts _parts;
    readonly BoardChanges _changes;
    readonly BoardLifecycle _life;
    readonly BoardPaint _paint;
    readonly RowScroller _scroller;
    readonly BoardLayout _layout;
    readonly RevealTimer _timer = new();
    string? _updateLabel;
    bool _synced;
    bool _told;

    public CompositionBoard(IUiQueue ui, IBoardActions actions, BoardFeed feed, BoardOptions? options = null)
    {
        _options = options ?? new BoardOptions();
        var row = new PrintRow(Random.Shared);
        var clock = new MotionClock();
        _scroller = new RowScroller(row, clock);
        var input = new BoardInput(row, _scroller, actions, ui);
        _board = new BoardContext(ui, actions, row, clock, input);
        _paint = new BoardPaint(ui, _options, row);
        _board.Theme = _paint.Theme;
        _board.Painting = _paint.Painting;
        _board.ReducedNow = () => _options.Reduced ?? !(_paint.Current?.AnimationsEnabled ?? true);
        input.Sight.Painting = _paint.Painting;
        input.Sight.Theme = () => _paint.Current;
        _parts = new BoardParts(_board, ids => _changes!.ApplyOrder(ids), () => _layout!.Hint());
        _life = new BoardLifecycle(_board, _paint, _scroller, _options);
        _layout = new BoardLayout(_board, _life, _paint, _scroller);
        _life.Lay = _layout.Lay;
        _changes = new BoardChanges(_board, _parts, _layout.Lay);
        _parts.Arrivals.ShowPrint = item => _scroller.Show(item, instant: !_board.Revealed);
        BoardFeedLink.Listen(feed, this);
        Wire(input);
    }

    /// <summary>A measurement of a reveal ("commit kind=cold ms=12.3"), for development tools.</summary>
    public event Action<string>? Measured;

    /// <summary>The pointer, or something carried from another app, left the board (and its lift margin): the app may tuck it.</summary>
    public event Action? PointerLeft;

    /// <summary>The pointer came onto the board (its lift margin, the tip) from off it: the app may mark it visited.</summary>
    public event Action? PointerArrived;

    /// <summary>A press beside the board on the pointer's way from the edge (it goes no further): the app tucks it.</summary>
    public event Action? PressedBeside;

    /// <summary>A short message from the board itself ("Can't pin that image"); it shows under the board too.</summary>
    public event Action<string>? Said;

    /// <summary>Words for screen readers, said politely (the board's tree raises them as notifications too), for development tools.</summary>
    public event Action<string>? Announced
    {
        add => _parts.Announcer.Spoken += value;
        remove => _parts.Announcer.Spoken -= value;
    }

    public LifeState State => _life.State;

    /// <summary>Whether the board moves with less motion now: Windows' animation effects are off, or the options ask for it.</summary>
    public bool Reduced => _board.Reduced;

    /// <summary>The board's window while it is made, else 0.</summary>
    public nint Window => _board.Frame?.Window.Handle ?? 0;

    /// <summary>The window that takes the pointer, the keyboard and screen readers while the board is made, else 0: what the app brings to the front to give the board the keyboard.</summary>
    public nint KeyboardWindow => _board.Frame?.Input.Handle ?? 0;

    /// <summary>The board on screen while its window shows, physical px.</summary>
    public Rect? BoardOnScreen => _life.OnScreen ? _board.Frame?.BoardOnScreen : null;

    /// <summary>The words on the notice now, or null when it is not up.</summary>
    public string? Notice => _parts.Notice.Showing;

    /// <summary>The board comes down at <paramref name="place"/>: the window is shown and the board swings down. The app's feed says the rest.</summary>
    public void Reveal(BoardPlace place)
    {
        Sync();
        _life.Place = _paint.Place = place;
        if (!_board.Revealed)
        {
            _board.Revealed = true;
            _board.Input.Revealed(true);
            _parts.Sounds.Ready();
        }
        _timer.Start(_life.State);
        _life.Reveal();
        if (_board.Frame is { } frame)
        {
            _timer.Mark("sync");
            _timer.Commit(frame.Compositor, "commit");
        }
    }

    /// <summary>The board, down, moves to <paramref name="place"/> (a new print's monitor) as it is; tucked, it only comes down there next.</summary>
    public void MoveTo(BoardPlace place)
    {
        _life.Place = _paint.Place = place;
        if (_board.Frame is { } frame && _life.OnScreen)
        {
            _layout.Lay(frame, glide: false);
            frame.Window.ShowAt(place);
            frame.Input.ShowAt(place);
        }
    }

    /// <summary>Ends the grace period now, as if it had run out (development tools, and memory pressure later).</summary>
    public void EndGrace() => _life.EndGrace();

    /// <summary>Presses the notice's Undo, as a click on it does; false if none is offered (development tools).</summary>
    public bool Undo() => _parts.Notice.TryUndo();

    /// <summary>Acts as if the GPU device were lost, to try the recovery (development tools).</summary>
    public void LoseDevice() => _life.LoseDevice();

    /// <summary>The middle of print <paramref name="index"/> as the row shows now, physical px on <see cref="KeyboardWindow"/>; null for none (development tools: a scripted drag).</summary>
    public (int X, int Y)? PrintPoint(int index) => _board.Input.Sight.PrintPoint(index);

    /// <summary>Shows the available update across reveals, or removes the button when the offer ends.</summary>
    public void ShowUpdate(string? label, Action open)
    {
        _board.OpenUpdates = label is null ? null : open;
        if (_updateLabel == label)
        {
            return;
        }
        _updateLabel = label;
        _board.Frame?.ShowUpdate(label);
        if (label is null)
        {
            _parts.Keyboard.Focus.Leave(KeyStop.Update);
        }
        _parts.Access.RowChanged();
    }

    public void Dispose()
    {
        _life.Dispose();
        _board.Input.Dispose();
    }

    /// <summary>The feed's Revealed: the board is down (shown here first if the host has not), with the speed as it is now.</summary>
    internal void Revealed(RevealReason reason, double motionScale)
    {
        _board.Clock.SetScale(motionScale);
        if (!_board.Revealed)
        {
            Reveal(_life.Place ?? BoardPlace.UnderPointer());
        }
        var was = _told;
        _told = true;
        if (!was)
        {
            _parts.Motions.GlintAll();
        }
        _parts.Arrivals.Revealed(was);
        _parts.Notice.Revealed(was);
        _parts.Announcer.Revealed();
        _parts.Keyboard.Revealed(reason, was);
        // The breeze is planned once the board is at rest: never on the reveal's own frames.
        _board.Timers.Later(was ? 0 : _board.Clock.RestMs(_board.Reduced), _parts.Gusts.Start);
    }

    /// <summary>The feed's Tucking: the board goes up; it hides once folded, and lets go of everything after the grace period.</summary>
    internal void Tuck()
    {
        if (!_board.Revealed)
        {
            return;
        }
        _board.Revealed = _told = false;
        _board.Input.Revealed(false);
        _parts.Order.Flush();
        _changes.Tucking();
        _parts.Arrivals.Tucking();
        _parts.Flights.AbortAll();
        _parts.Keyboard.Tucking();
        _parts.Tip.Drop();
        _parts.Notice.Tucking();
        _parts.Announcer.Tucking();
        _parts.Gusts.Stop();
        _board.Timers.CancelAll();
        _life.Tuck();
    }

    internal BoardChanges Changes => _changes;

    internal void Preview(MotionPreview preview, bool wasDown) => _parts.Preview(preview, wasDown);

    internal void DragStarted(string id)
    {
        _board.Input.DragStarted(id);
        _parts.Gusts.Stop();
    }

    internal void DragEnded(string id)
    {
        _board.Input.DragEnded(id);
        _parts.Gusts.Start();
    }

    internal void ShowNotice(string text) => _parts.Notice.Notice(text);

    /// <summary>The feed's Cleared: the prints fall one after another and the notice offers Undo.</summary>
    internal void Cleared(IReadOnlyList<Core.Prints.Print> prints, Action undo, Action dismiss) =>
        _parts.Clearing.Clear(prints, undo, dismiss, (id, delay, seen) => _changes.Removed(id, Removal.Clear, delay, seen));

    internal void SetLook(BoardLook look)
    {
        _board.Look = look;
        _board.Clock.SetScale(look.MotionScale);
        _paint.Appear(look, _board.Frame);
        if (!look.Sound)
        {
            _parts.Sounds.Stop();
        }
    }

    /// <summary>The first reveal: the prints the app already has, in row order, and the look.</summary>
    void Sync()
    {
        if (_synced)
        {
            return;
        }
        _synced = true;
        var snapshot = _board.Actions.Ready();
        SetLook(snapshot.Look);
        _changes.Synced(snapshot.Prints);
    }

    void Wire(BoardInput input)
    {
        _paint.Changed += () =>
        {
            _paint.Paint(_board.Frame, _life.OnScreen);
            _board.Frame?.PaintCards(_paint.Painting());
        };
        _paint.AnimationsChanged += _parts.ReducedChanged;
        _scroller.Heading += heading => _board.Frame?.Views.Wake(_board.Row, PrintViews.AheadShare, _paint.Theme(), _paint.Painting(), heading);
        _parts.Tip.Moved += () =>
        {
            input.Sight.Tip = _parts.Tip.Area is null ? null : _parts.Tip;
            _board.Frame?.Tip = _parts.Tip.Area;
        };
        input.Pointer.PointerLeft += () => PointerLeft?.Invoke();
        input.Pointer.PointerArrived += () => PointerArrived?.Invoke();
        input.Pointer.BesidePressed += () => PressedBeside?.Invoke();
        input.DragLeft += () => PointerLeft?.Invoke();
        _parts.Gusts.Follow(input.Pointer.Hover);
        _parts.Clearing.Lay = _layout.Lay;
        _parts.Drag.Lay = _layout.Lay;
        input.Said += text =>
        {
            Said?.Invoke(text);
            _parts.Notice.Notice(text);
        };
        input.Covered += _layout.Cover;
        _life.Made += frame => frame.ShowUpdate(_updateLabel);
        _life.Made += frame => frame.Views.Changed += (item, made) =>
        {
            if (made)
            {
                _parts.Keyboard.Focus.Woke(item);
            }
            _parts.Access.RowChanged();
        };
        _life.Measured += line => Measured?.Invoke(line);
        _life.Shown += () => _board.Frame?.PaintCards(_paint.Painting());
        _life.Drawn += Drawn;
        _life.Hidden += _parts.Hidden;
        _life.Releasing += () =>
        {
            _parts.Leaving.ForgetAll();
            _parts.Notice.Release();
            _parts.Tip.Drop();
        };
        _timer.Measured += line => Measured?.Invoke(line);
    }

    void Drawn()
    {
        if (_board.Frame is not { } frame)
        {
            return;
        }
        frame.PaintCards(_paint.Painting());
        _timer.Commit(frame.Compositor, "prints");
        _parts.Notice.DevicesReady();
        _parts.Flights.DevicesReady();
    }
}