using Tack.Board.Prints;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Motion;
using Tack.Core.Threading;
using Tack.Windows.Input;

namespace Tack.Board.Input;

/// <summary>
/// The pointer on the board, as the XAML board's gestures: click to copy,
/// double click to open, hold to edit, drag along the row or out
/// (<see cref="PrintDrags"/>), right click for the menu
/// (<see cref="GestureMachine"/> decides which), the Keep and unpin buttons
/// (<see cref="ButtonPresses"/>), the hover look (<see cref="HoverLook"/>)
/// and the wheel. A press keeps the pointer (a capture) until the button comes
/// up, wherever it goes. Nothing waits while tucked: a click still waiting
/// copies as the board goes. UI thread only.
/// </summary>
sealed class BoardPointer : IBoardPointer
{
    readonly GestureMachine _machine = new(MouseSettings.DoubleClickMs(), MouseSettings.DragPx());
    readonly BoardSight _sight;
    readonly IUiQueue _ui;
    readonly GestureOutcomes _outcomes;
    readonly ButtonPresses _buttons;
    readonly PrintDragOut _drag;
    IUiTimer? _due;
    PrintItem? _sinking;

    public BoardPointer(BoardSight sight, Services.Pinboard.IBoardActions actions, IUiQueue ui, PrintDragOut drag)
    {
        (_sight, _ui, _drag) = (sight, ui, drag);
        Hover = new HoverLook(sight, ui);
        // Dropped elsewhere, the pointer is off the board: it is heard to have left only now.
        drag.Ended += () =>
        {
            if (_sight.Frame?.Input.HasPointer() == false)
            {
                Left();
            }
        };
        Drags = new PrintDrags(sight, drag, Hover);
        _outcomes = new GestureOutcomes(sight, actions, Drags);
        _buttons = new ButtonPresses(sight, actions);
    }

    /// <summary>A print dragged along the row, or out.</summary>
    public PrintDrags Drags { get; }

    /// <summary>The pointer left the board: the app may tuck it.</summary>
    public event Action? PointerLeft;

    /// <summary>The pointer came onto the board: the app may mark it visited.</summary>
    public event Action? PointerArrived;

    /// <summary>A press beside the board on the pointer's way from the edge: the app tucks it.</summary>
    public event Action? BesidePressed;

    public void Arrived() => PointerArrived?.Invoke();

    public void PressedBeside() => BesidePressed?.Invoke();

    public HoverLook Hover { get; }

    public bool Holding => _machine.PressId is not null || _buttons.Armed;

    public void Moved(int px, int py)
    {
        var (x, y) = _sight.Logical(px, py);
        Hover.Pointer = (x, y);
        if (Drags.Along)
        {
            Drags.Moved(x, y);
            return;
        }
        if (_machine.Sinking)
        {
            Run(_machine.Move(x, y, Now()));
            Sync();
        }
        var hit = _sight.Hit(x, y);
        if (_buttons.Armed)
        {
            _buttons.Moved(hit);
            return;
        }
        if (_machine.PressId is not null)
        {
            return;
        }
        if (_sight.ItemOf(hit) is not { } item)
        {
            Hover.Clear();
            return;
        }
        Hover.Set(item);
        Hover.Lean(item, hit.X, hit.Y);
        _buttons.Over(item, hit.Part);
    }

    public void Pressed(PointerButton button, int px, int py)
    {
        var (x, y) = _sight.Logical(px, py);
        var hit = _sight.Hit(x, y);
        if (button != PointerButton.Left || !_sight.Revealed || _sight.ItemOf(hit) is not { } item)
        {
            return;
        }
        if (hit.Part is HitPart.Keep or HitPart.Unpin)
        {
            // A button stays out of the press gestures: it never copies, edits or drags the print.
            _buttons.Press(item, hit.Part);
            _sight.Capture(true);
            return;
        }
        Run(_machine.Press(item.Id, button, x, y, Now()));
        if (_machine.PressId == item.Id && _machine.Sinking)
        {
            _sight.Capture(true);
            Hover.Set(item);
        }
        Sync();
    }

    public void Released(PointerButton button, int px, int py)
    {
        var (x, y) = _sight.Logical(px, py);
        var hit = _sight.Hit(x, y);
        if (_buttons.Armed)
        {
            _buttons.Release(hit, button == PointerButton.Left);
            _sight.Capture(false);
            Hover.Rehover();
            return;
        }
        if (button == PointerButton.Right)
        {
            if (_sight.ItemOf(hit) is { } menu)
            {
                Menu(menu);
            }
            return;
        }
        if (_machine.PressId is not { } id)
        {
            return;
        }
        Drags.Released();
        Run(_machine.Release(button, Now()));
        _sight.Capture(false);
        Sync();
        if (_sight.Find(id) is { } pressed && _sight.ItemOf(hit) != pressed)
        {
            Hover.Leave(pressed);
            Hover.Rehover();
        }
    }

    public void Wheel(int delta, bool horizontal, bool touchpad, bool control) => _sight.Wheel(delta, horizontal, touchpad, control);

    /// <summary>
    /// The pointer is gone: the hover goes, unless a press is held. While a
    /// print is dragged out its loop holds the pointer, so the board says it
    /// left only if it is off the board when the drag ends, as the XAML
    /// board's polling found it.
    /// </summary>
    public void Left()
    {
        Hover.Pointer = null;
        if (_machine.PressId is null && !_buttons.Armed)
        {
            Hover.Clear();
        }
        if (!_drag.Active)
        {
            PointerLeft?.Invoke();
        }
    }

    public void CaptureLost()
    {
        _buttons.Cancel();
        if (Drags.Along)
        {
            // Taken away mid-carry: the row goes back, and the press is over.
            Drags.Cancel();
            _machine.EndPress();
        }
        // A press not dragged is over; a drag out's waits for the drag to end.
        _machine.Cancel();
        Sync();
    }

    /// <summary>The keyboard opened a print's menu: a right click in the next moments opens none.</summary>
    public void KeyboardMenuAsked() => _machine.KeyboardMenuAsked(Now());

    /// <summary>The row started (<paramref name="moving"/>) or stopped scrolling under the pointer.</summary>
    public void ScrollChanged(bool moving)
    {
        Hover.Scrolling = moving;
        if (!moving)
        {
            Hover.Rehover();
        }
        else if (_machine.PressId is null)
        {
            Hover.Clear();
        }
    }

    /// <summary>The board goes up: a waiting click copies now, and nothing is held or hovered.</summary>
    public void Tucking()
    {
        Drags.Cancel();
        Run(_machine.Flush(Now()));
        _buttons.Cancel();
        _sight.Capture(false);
        Hover.Clear();
        Hover.Pointer = null;
        Hover.Scrolling = false;
        Sync();
    }

    /// <summary>A print left the board.</summary>
    public void Removed(PrintItem item)
    {
        Drags.Forget(item);
        _machine.Forget(item.Id);
        _buttons.Forget(item);
        Hover.Forget(item);
        if (_sinking == item)
        {
            _sinking = null;
        }
        Sync();
    }

    /// <summary>A print's file is being dragged out: it peels off, and loses the hover.</summary>
    public void DragStarted(PrintItem item)
    {
        Hover.Leave(item);
        item.View?.SetDragging(true);
        Sync();
    }

    public void DragEnded(string id, PrintItem? item)
    {
        if (_machine.PressId == id)
        {
            _machine.EndPress();
        }
        item?.View?.SetDragging(false);
        Sync();
        Hover.Rehover();
    }

    void Menu(PrintItem item)
    {
        if (!_sight.Revealed)
        {
            return;
        }
        Run(_machine.Menu(item.Id, Now()));
        if (_machine.PressId is null)
        {
            _sight.Capture(false);
        }
        Sync();
    }

    void Run(IReadOnlyList<GestureOutcome> outcomes) => _outcomes.Run(outcomes, _machine.PressedAt, Hover.Pointer);

    /// <summary>Brings the sinking look up to the machine's, and waits for whatever falls due next.</summary>
    void Sync()
    {
        Hover.Holding = Holding;
        var sinking = _machine.Sinking && _machine.PressId is { } id ? _sight.Find(id) : null;
        if (sinking != _sinking)
        {
            _sinking?.View?.SetPressing(false);
            sinking?.View?.SetPressing(true);
            _sinking = sinking;
        }
        _due?.Stop();
        _due = null;
        if (_machine.NextDue is { } due && _sight.Revealed)
        {
            var wait = MotionClock.Fixed(Math.Max(0, due - Now()), "a gesture's times are physical");
            _due = _ui.CreateTimer(TimeSpan.FromMilliseconds(wait), () =>
            {
                _due = null;
                Run(_machine.Due(Now()));
                Sync();
            });
            _due.Start();
        }
    }

    static long Now() => Environment.TickCount64;
}
