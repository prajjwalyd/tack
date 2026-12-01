using Tack.Core.Diagnostics;
using Tack.Windows.Foreground;

namespace Tack.Services;

/// <summary>
/// The board and the keyboard. Brought down with the show-or-hide shortcut,
/// the board takes the keyboard so the arrow keys, Enter, Delete and Esc work
/// on it, and when it goes the window that had the keyboard gets it back.
/// A user-requested clear also takes focus so Ctrl+Z and the Undo button work.
/// The board's keyboard window is asked for each time: the board makes a new
/// one each time it is made. On the UI thread.
/// </summary>
public sealed class BoardFocus(Func<nint> board)
{
    nint _window;
    nint? _previous;
    bool _taken;

    /// <summary>Takes the keyboard; whether the board has it.</summary>
    public bool Take()
    {
        var window = board();
        if (window == 0 || Focus.Take(window) is not { } previous)
        {
            DevTrace.Write("keyboard: the board could not take the focus");
            return false;
        }
        // Taken again for the same reveal, the window that had the keyboard first is still the one to give it back to.
        if (!_taken || _window != window)
        {
            _previous = previous != window ? previous : null;
        }
        (_window, _taken) = (window, true);
        return true;
    }

    /// <summary>Gives the keyboard back to the window that had it, if the board still has it.</summary>
    public void GiveBack()
    {
        if (!_taken)
        {
            return;
        }
        _taken = false;
        Focus.GiveBack(_window, _previous);
        (_window, _previous) = (0, null);
    }
}
