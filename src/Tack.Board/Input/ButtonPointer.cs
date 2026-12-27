using Tack.Core.Geometry;
using Tack.Core.Pinboard.Input;

namespace Tack.Board.Input;

/// <summary>
/// The pointer as the board's input window hears it, with the board's own
/// buttons taken first: the tip slip's close button, the two in the felt's
/// corners (the broom and Update) and the notice's Undo. Over one it lights; a
/// left press there and a release on it press it, and neither reaches the
/// prints. A press held on a print or its buttons keeps the pointer, so a
/// button it crosses neither lights nor takes its moves. Everything else goes
/// on to <see cref="BoardPointer"/>.
/// </summary>
sealed class ButtonPointer(BoardPointer board, BoardSight sight) : IBoardPointer
{
    /// <summary>The button a left press went down on, held until the release.</summary>
    KeyStop? _pressed;

    /// <summary>A button went down anywhere the board takes the pointer: the keyboard's ring hides until the next key.</summary>
    public event Action? Pressing;

    public void Moved(int x, int y)
    {
        var at = Logical(x, y);
        Light(at);
        if (_pressed is not null)
        {
            return;
        }
        if (!board.Holding && On(at) is not null)
        {
            // A button lies over the prints: the print under it is not hovered.
            board.Hover.Pointer = at;
            board.Hover.Clear();
            return;
        }
        board.Moved(x, y);
    }

    public void Pressed(PointerButton button, int x, int y)
    {
        Pressing?.Invoke();
        _pressed = button == PointerButton.Left ? On(Logical(x, y)) : null;
        if (_pressed is null)
        {
            board.Pressed(button, x, y);
            return;
        }
        sight.Capture(true);
        Light(Logical(x, y));
        sight.Frame?.Buttons.HideTips();
    }

    public void Released(PointerButton button, int x, int y)
    {
        if (_pressed is not { } pressed)
        {
            board.Released(button, x, y);
            return;
        }
        _pressed = null;
        sight.Capture(false);
        var at = Logical(x, y);
        Light(at);
        if (button == PointerButton.Left && On(at) == pressed)
        {
            sight.Press(pressed);
        }
    }

    public void Wheel(int delta, bool horizontal, bool touchpad, bool control) => board.Wheel(delta, horizontal, touchpad, control);

    public void Left()
    {
        Light(null);
        board.Left();
    }

    public void Arrived() => board.Arrived();

    public void PressedBeside() => board.PressedBeside();

    /// <summary>The press no longer holds the pointer, however it ended (released, or taken by another window).</summary>
    public void CaptureLost()
    {
        sight.Held(false);
        _pressed = null;
        Light(null);
        board.CaptureLost();
    }

    /// <summary>Lights the button under the pointer (<paramref name="at"/>, logical px; null: gone).</summary>
    void Light((double X, double Y)? at)
    {
        var on = at is { } point && !board.Holding ? On(point) : null;
        sight.Tip?.Hover(on == KeyStop.Tip);
        sight.Frame?.Buttons.Pointer(on);
        sight.Notice?.SetUndoPointer(on == KeyStop.Undo, _pressed == KeyStop.Undo);
    }

    /// <summary>The button at a point (logical px on the window), if any.</summary>
    KeyStop? On((double X, double Y) at)
    {
        var (x, y) = at;
        if (sight.Tip?.OnClose(x, y) == true)
        {
            return KeyStop.Tip;
        }
        if (sight.Notice?.UndoRect is { } undo && Inside(undo, x, y))
        {
            return KeyStop.Undo;
        }
        return sight.Revealed ? sight.Frame?.Buttons.On(x, y) : null;
    }

    (double X, double Y) Logical(int x, int y) => sight.Logical(x, y);

    static bool Inside(LogicalRect rect, double x, double y) => x >= rect.X && x < rect.X + rect.W && y >= rect.Y && y < rect.Y + rect.H;
}
