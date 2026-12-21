using Tack.Core.Pinboard.Input;

namespace Tack.Board.Input;

/// <summary>
/// The pointer as the board's input window hears it, with the tip slip's
/// close button taken first, as the XAML board's slip took its own clicks:
/// over the button it brightens, and a left click there closes the tip and
/// never reaches the prints. Everything else goes on to <see cref="BoardPointer"/>.
/// </summary>
sealed class TipPointer(BoardPointer board, BoardSight sight) : IBoardPointer
{
    bool _pressed;

    /// <summary>A button went down anywhere the board takes the pointer: the keyboard's ring hides until the next key.</summary>
    public event Action? Pressing;

    public void Moved(int x, int y)
    {
        sight.Tip?.Hover(OnClose(x, y));
        board.Moved(x, y);
    }

    public void Pressed(PointerButton button, int x, int y)
    {
        Pressing?.Invoke();
        _pressed = button == PointerButton.Left && OnClose(x, y);
        if (!_pressed)
        {
            board.Pressed(button, x, y);
        }
    }

    public void Released(PointerButton button, int x, int y)
    {
        if (!_pressed)
        {
            board.Released(button, x, y);
            return;
        }
        _pressed = false;
        if (button == PointerButton.Left && OnClose(x, y))
        {
            sight.Tip?.Close();
        }
    }

    public void Wheel(int delta, bool horizontal, bool touchpad, bool control) => board.Wheel(delta, horizontal, touchpad, control);

    public void Left()
    {
        sight.Tip?.Hover(false);
        board.Left();
    }

    public void CaptureLost() => board.CaptureLost();

    bool OnClose(int x, int y)
    {
        var (lx, ly) = sight.Logical(x, y);
        return sight.Tip?.OnClose(lx, ly) == true;
    }
}
