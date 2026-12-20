using Tack.Board.Feedback;
using Tack.Board.Input;
using Tack.Board.Prints;
using Tack.Core.Diagnostics;
using Tack.Core.Pinboard.Input;
using Tack.Core.Reveal;
using Tack.Core.Threading;

namespace Tack.Board.Keys;

/// <summary>
/// The keyboard on the board, as the XAML board's, after the show-or-hide
/// shortcut brought it down or a clear offered Undo: the board takes the
/// keyboard and focuses the first print (or the one focused last time),
/// which gets the focus ring and, once the board is at rest, the hover look.
/// Left, Right, Home and End move along the row and scroll the print into
/// view, and with Ctrl move the print itself (<see cref="KeyboardMove"/>);
/// Enter copies, Ctrl+Enter opens, K keeps, Delete unpins, the menu key
/// or Shift+F10 opens the menu under the print, Esc tucks, and Tab goes round
/// the row and the buttons that show (the tip's close, the broom, Undo),
/// which Enter or Space presses; Ctrl+Z undoes a clear (<see cref="StopKeys"/>).
/// A pointer press hides the ring until the next key. When the focused print
/// is unpinned the next one takes the focus, else the previous. On tuck the
/// board lets go and the keyboard goes back to the app that had it. UI thread only.
/// </summary>
sealed class BoardKeyboard : IBoardKeys
{
    readonly BoardContext _board;
    readonly KeyboardMove _moves;
    IUiTimer? _hoverLater;

    /// <summary>The board took the keyboard for this reveal and owes it back.</summary>
    bool _took;

    public BoardKeyboard(BoardContext board, TipSlip tip, NoticePill notice, KeyboardMove moves)
    {
        (_board, _moves) = (board, moves);
        Focus = new KeyboardFocus(board, tip, notice);
        Buttons = new ButtonKeys(board, Focus, tip, notice);
        Buttons.UndoOffered += TakeForUndo;
        board.Input.Sight.Notice = notice;
        board.Input.Sight.Press = Buttons.Press;
        board.Held = () => Focus.Item;
        board.Input.Taker.Pressing += () => Focus.Ringed = false;
        board.Input.Sight.Scroller.MovingChanged += moving =>
        {
            if (!moving)
            {
                Rehover();
            }
        };
    }

    public KeyboardFocus Focus { get; }

    /// <summary>The tip's close, the broom and Undo, pressed from the keyboard or a screen reader.</summary>
    public ButtonKeys Buttons { get; }

    /// <summary>The print with the keyboard's focus: the board's selection.</summary>
    public PrintItem? Focused => Focus.Item;

    /// <summary>The window has the keyboard (its own, or the system's foreground).</summary>
    public bool HasKeyboard => _board.Frame?.Input.HasKeyboard() == true;

    /// <summary>The window got or lost the keyboard: screen readers hear where the focus is.</summary>
    public event Action<bool>? KeyboardChanged;

    HoverLook Hover => _board.Input.Pointer.Hover;

    /// <summary>A screen reader selected <paramref name="item"/>: the focus moves there, ring or not as it was (the keyboard only if the board has it).</summary>
    public void Select(PrintItem item) => FocusOn(item);

    /// <summary>A screen reader put the focus on a button.</summary>
    public void FocusStop(KeyStop stop)
    {
        Focus.Stop = stop;
        TakeKeyboard();
    }

    /// <summary>The focused print gets its hover look back, if the keyboard drives (the row stopped scrolling).</summary>
    public void Rehover()
    {
        if (Focus.Item is { } item && Focus.Ringed && Focus.Stop == KeyStop.Row && _board.Revealed)
        {
            Hover.Set(item);
        }
    }

    /// <summary>Keeps <paramref name="item"/>, or stops keeping it.</summary>
    public void Keep(PrintItem item)
    {
        if (!item.Leaving)
        {
            _board.Actions.SetKept(item.Id, !item.Print.Kept);
        }
    }

    /// <summary>The feed's Revealed: brought down by the shortcut, the board takes the keyboard.</summary>
    public void Revealed(RevealReason reason, bool wasRevealed)
    {
        if (reason != RevealReason.Hotkey)
        {
            return;
        }
        _took = true;
        Focus.Ringed = true;
        FocusOn(Focus.Item ?? _board.Row.Items.FirstOrDefault(), wasRevealed ? 0 : _board.Clock.RestMs(_board.Reduced));
        if (_board.Actions.TakeFocus())
        {
            TakeKeyboard();
        }
        // The window comes to the front a moment after it asks: the keyboard is taken again then, in case the first was lost.
        _board.Ui.Post(() =>
        {
            if (_took && _board.Revealed)
            {
                TakeKeyboard();
            }
        });
    }

    /// <summary>The ring goes and the board lets go of the keyboard (the pointer's side clears the hover look).</summary>
    public void Tucking()
    {
        _board.Timers.Cancel(_hoverLater);
        _hoverLater = null;
        Focus.Stop = KeyStop.Row;
        Focus.Ringed = false;
        if (_took)
        {
            _took = false;
            _board.Actions.ReleaseFocus();
        }
    }

    /// <summary>A print at <paramref name="index"/> left the row: the focus on it goes to the next print, else the previous.</summary>
    public void Removed(PrintItem item, int index)
    {
        if (!Focus.Holds(item))
        {
            return;
        }
        var hadKeyboard = HasKeyboard && Focus.Stop == KeyStop.Row;
        Focus.Rove(null);
        if (!hadKeyboard && !_took)
        {
            return;
        }
        var row = _board.Row.Items;
        var next = KeyboardNav.AfterRemoval(index, row.Count);
        FocusOn(next >= 0 ? row[next] : null);
    }

    public bool KeyDown(int virtualKey, bool repeat)
    {
        if (!_board.Revealed)
        {
            return false;
        }
        if (KeyboardNav.KeyOf(virtualKey) == BoardKey.Escape && _board.Input.Pointer.Drags.Along)
        {
            // Esc gives up a print carried along the row, and only that.
            _board.Input.Pointer.Drags.Cancel();
            return true;
        }
        var row = _board.Row.Items;
        var focused = Focus.Item is { } item ? _board.Row.IndexOf(item) : -1;
        var command = StopKeys.Decide(KeyboardNav.KeyOf(virtualKey), HeldKeys.Now(), repeat, focused, row.Count, Focus.Stop, Focus.Shown);
        if (!command.Handled)
        {
            return false;
        }
        if (command.ShowsRing)
        {
            Focus.Ringed = true;
        }
        Act(command, focused >= 0 ? row[focused] : null);
        return true;
    }

    public void FocusChanged(bool on) => KeyboardChanged?.Invoke(on);

    /// <summary>Another window was activated, so the board lost the keyboard it took (only then is its window active): the app may tuck it, as on a click elsewhere.</summary>
    public void Deactivated() => _board.Actions.KeyboardLost();

    void Act(KeyboardCommand command, PrintItem? item)
    {
        switch (command.Action)
        {
            case KeyboardAction.Move:
                FocusOn(_board.Row.Items[command.Target]);
                break;
            case KeyboardAction.Copy when item is not null:
                _ = Copy(item.Id);
                break;
            case KeyboardAction.Open when item is not null:
                _board.Actions.Open(item.Id);
                break;
            case KeyboardAction.Keep when item is not null:
                Keep(item);
                break;
            case KeyboardAction.Unpin when item is not null:
                _board.Actions.Discard(item.Id);
                break;
            case KeyboardAction.Menu when item is not null:
                // A right click in the next moments is not a second menu.
                _board.Input.Pointer.KeyboardMenuAsked();
                _board.Actions.ShowMenu(item.Id, _board.Input.Sight.MenuPoint(item));
                break;
            case KeyboardAction.Tuck:
                _board.Actions.Hide();
                break;
            case KeyboardAction.ToStop:
                if ((KeyStop)command.Target != KeyStop.Row)
                {
                    Hover.Clear();
                }
                Focus.Stop = (KeyStop)command.Target;
                Rehover();
                break;
            case KeyboardAction.Press:
                Buttons.Press((KeyStop)command.Target);
                Rehover();
                break;
            case KeyboardAction.Undo:
                Buttons.Press(KeyStop.Undo);
                break;
            case KeyboardAction.Reorder when item is not null:
                _moves.Move(item, command.Target);
                break;
        }
    }

    /// <summary>
    /// A clear offers Undo: the board takes the keyboard if it has not, and
    /// the row's focus is the keyboard's again, so Ctrl+Z and Tab work at once.
    /// </summary>
    void TakeForUndo()
    {
        if (!_took && !_board.Actions.TakeFocus())
        {
            return;
        }
        _took = true;
        Focus.Rove(Focus.Item);
        TakeKeyboard();
    }

    /// <summary>
    /// Focuses <paramref name="item"/>, or the board itself when there is none,
    /// shows it if the row scrolls, and gives it the hover look after
    /// <paramref name="hoverAfterMs"/> (not while the board still swings down).
    /// </summary>
    void FocusOn(PrintItem? item, double hoverAfterMs = 0)
    {
        Focus.Rove(item);
        _board.Timers.Cancel(_hoverLater);
        _hoverLater = null;
        if (item is null)
        {
            Hover.Clear();
            return;
        }
        _board.Input.Sight.Scroller.Show(item, instant: !_board.Revealed);
        if (hoverAfterMs > 0)
        {
            _hoverLater = _board.Timers.Later(hoverAfterMs, () =>
            {
                _hoverLater = null;
                Rehover();
            });
            return;
        }
        Rehover();
    }

    /// <summary>Gives the window the keyboard, only while the board holds it: a screen reader's pick never takes it from another app.</summary>
    void TakeKeyboard()
    {
        if (_took)
        {
            _board.Frame?.Input.TakeKeyboard();
        }
    }

    async Task Copy(string id)
    {
        try
        {
            await _board.Actions.CopyAsync(id);
        }
        catch (Exception e)
        {
            DevTrace.Write($"board: copying {id} failed: {e.Message}");
        }
    }
}
