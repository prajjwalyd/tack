using Tack.Board.Feedback;
using Tack.Core.Pinboard.Input;

namespace Tack.Board.Keys;

/// <summary>
/// The board's buttons for the keyboard and screen readers: the tip's close,
/// the broom, Update and the notice's Undo each press as a click does, and a button
/// that goes takes the focus back to the row. A clear offering Undo brings
/// the keyboard to the board, so Ctrl+Z and Tab to Undo work at once. UI thread
/// only.
/// </summary>
sealed class ButtonKeys
{
    readonly BoardContext _board;
    readonly KeyboardFocus _focus;
    readonly TipSlip _tip;
    readonly NoticeSlip _notice;

    public ButtonKeys(BoardContext board, KeyboardFocus focus, TipSlip tip, NoticeSlip notice)
    {
        (_board, _focus, _tip, _notice) = (board, focus, tip, notice);
        // A tip closed by the pointer, or gone with a tuck, takes the keyboard's focus back to the row.
        tip.Moved += () =>
        {
            if (!tip.Shows)
            {
                focus.Leave(KeyStop.Tip);
            }
        };
        notice.UndoChanged += () =>
        {
            if (notice.OffersUndo)
            {
                UndoOffered?.Invoke();
            }
            else
            {
                focus.Leave(KeyStop.Undo);
            }
        };
    }

    /// <summary>A clear offers Undo: the board takes the keyboard.</summary>
    public event Action? UndoOffered;

    /// <summary>Presses the button at <paramref name="stop"/>; false if it is not there to press.</summary>
    public bool Press(KeyStop stop)
    {
        switch (stop)
        {
            case KeyStop.Tip when _tip.Shows:
                _tip.Close();
                _focus.Leave(KeyStop.Tip);
                return true;
            case KeyStop.Update when _board.Revealed && _board.OpenUpdates is { } open:
                open();
                return true;
            case KeyStop.Clear:
                return Clear();
            case KeyStop.Undo:
                return _notice.TryUndo();
            default:
                return false;
        }
    }

    /// <summary>The broom: the app clears every unkept print, while the board is down and has some.</summary>
    public bool Clear()
    {
        if (!_board.Revealed || _board.Row.UnkeptCount == 0)
        {
            return false;
        }
        // The broom goes with the prints; the keyboard goes back to the row, where Undo's keys work.
        _focus.Leave(KeyStop.Clear);
        _board.Actions.Clear();
        return true;
    }
}
