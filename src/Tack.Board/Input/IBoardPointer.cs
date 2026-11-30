using Tack.Core.Pinboard.Input;

namespace Tack.Board.Input;

/// <summary>
/// What the board's input window hears from the pointer, in physical px
/// relative to the board's window (the input window lies exactly over it).
/// Called on the UI thread from the window procedure.
/// </summary>
interface IBoardPointer
{
    void Moved(int x, int y);

    void Pressed(PointerButton button, int x, int y);

    void Released(PointerButton button, int x, int y);

    /// <summary>A wheel step of <paramref name="delta"/> 120ths of a notch; a touchpad's own, or with Ctrl held.</summary>
    void Wheel(int delta, bool horizontal, bool touchpad, bool control);

    /// <summary>The pointer left the board (the input window's region).</summary>
    void Left();

    /// <summary>The window lost the pointer it had captured for a press.</summary>
    void CaptureLost();
}
