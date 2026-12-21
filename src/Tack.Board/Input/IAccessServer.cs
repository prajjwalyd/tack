namespace Tack.Board.Input;

/// <summary>
/// The board's screen-reader tree as its input window serves it: UI
/// Automation asks the window for it (<c>WM_GETOBJECT</c>), and the window
/// says when it goes. Called on the UI thread from the window procedure.
/// </summary>
interface IAccessServer
{
    /// <summary>Answers <c>WM_GETOBJECT</c> for UI Automation's root; null for any other object, which Windows answers itself.</summary>
    nint? Answer(nint window, nuint wParam, nint lParam);

    /// <summary>The window is about to be destroyed: UI Automation lets go of everything it was given.</summary>
    void Closing(nint window);
}
