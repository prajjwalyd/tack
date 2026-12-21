namespace Tack.Board.Input;

/// <summary>
/// What the board's input window hears from the keyboard, while it has the
/// keyboard. Called on the UI thread from the window procedure.
/// </summary>
interface IBoardKeys
{
    /// <summary>A key went down (<paramref name="repeat"/>: held, repeating); whether the board took it.</summary>
    bool KeyDown(int virtualKey, bool repeat);

    /// <summary>The window got the keyboard (true) or lost it.</summary>
    void FocusChanged(bool on);

    /// <summary>The window stopped being the active window: another was activated, by a click elsewhere or from the keyboard.</summary>
    void Deactivated();
}
