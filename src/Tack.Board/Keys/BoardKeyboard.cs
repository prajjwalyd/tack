using Tack.Board.Feedback;
using Tack.Board.Input;
using Tack.Board.Prints;
using Tack.Core.Diagnostics;
using Tack.Core.Pinboard.Input;
using Tack.Core.Reveal;
using Tack.Core.Threading;

namespace Tack.Board.Keys;

/// <summary>
/// The keyboard on the board, as the XAML board's, only after the
/// show-or-hide shortcut brought it down: the board takes the keyboard and
/// focuses the first print (or the one focused last time), which gets the
/// focus ring and, once the board is at rest, the hover look. Left, Right,
/// Home and End move along the row and scroll the print into view; Enter
/// copies, Ctrl+Enter opens, K keeps, Delete unpins, the menu key or
/// Shift+F10 opens the menu under the print, Esc tucks, and Tab stays in the
/// row (<see cref="KeyboardNav"/>), or, while the tip shows, goes to its
/// close button, which Enter or Space presses (<see cref="TipKeys"/>). A
/// pointer press hides the ring until the next key. When the focused print
/// is unpinned the next one takes the focus, else the previous. On tuck the
/// board lets go and the keyboard goes back to the app that had it. UI thread only.
/// </summary>
sealed class BoardKeyboard : IBoardKeys
{
    readonly BoardContext _board;
    readonly TipSlip _tip;
    IUiTimer? _hoverLater;

    /// <summary>The board took the keyboard for this reveal and owes it back.</summary>
    bool _took;

    public BoardKeyboard(BoardContext board, TipSlip tip)
    {
        (_board, _tip) = (board, tip);
        Focus = new KeyboardFocus(board, tip);
        board.Held = () => Focus.Item;
        board.Input.Taker.Pressing += () => Focus.Ringed = false;
        board.Input.Sight.Scroller.MovingChanged += moving =>
        {
            if (!moving)
            {
                Rehover();
            }
        };
        // A tip closed by the pointer, or gone with a tuck, takes the keyboard's focus back to the row.
        tip.Moved += () =>
        {
            if (!tip.Shows)
            {
                Focus.OnTip = false;
            }
        };
    }

    public KeyboardFocus Focus { get; }

    /// <summary>The print with the keyboard's focus: the board's selection.</summary>
    public PrintItem? Focused => Focus.Item;

    /// <summary>The window has the keyboard (its own, or the system's foreground).</summary>
    public bool HasKeyboard => _board.Frame?.Input.HasKeyboard() == true;

    /// <summary>The window got or lost the keyboard: screen readers hear where the focus is.</summary>
    public event Action<bool>? KeyboardChanged;

    HoverLook Hover => _board.Input.Pointer.Hover;

    /// <summary>A screen reader selected <paramref name="item"/>: the focus moves there, ring or not as it was (the keyboard only if the board has it).</summary>
    public void Select(PrintItem item) => FocusOn(item);

    /// <summary>A screen reader put the focus on the tip's close button.</summary>
    public void FocusTip()
    {
        Focus.OnTip = true;
        TakeKeyboard();
    }

    /// <summary>The focused print gets its hover look back, if the keyboard drives (the row stopped scrolling).</summary>
    public void Rehover()
    {
        if (Focus.Item is { } item && Focus.Ringed && !Focus.OnTip && _board.Revealed)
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

    /// <summary>The tip's close button was pressed (a key or a screen reader): the tip goes, and the focus goes back to the row.</summary>
    public void CloseTip()
    {
        _tip.Close();
        Focus.OnTip = false;
        Rehover();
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
        Focus.OnTip = false;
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
        var hadKeyboard = HasKeyboard && !Focus.OnTip;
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
        var row = _board.Row.Items;
        var focused = Focus.Item is { } item ? _board.Row.IndexOf(item) : -1;
        var key = KeyboardNav.KeyOf(virtualKey);
        var held = HeldKeys.Now();
        var command = _tip.Shows
            ? TipKeys.Decide(key, held, repeat, focused, row.Count, Focus.OnTip)
            : KeyboardNav.Decide(key, held, repeat, focused, row.Count);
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
                _board.Actions.ShowMenu(item.Id, MenuPoint(item));
                break;
            case KeyboardAction.Tuck:
                _board.Actions.Hide();
                break;
            case KeyboardAction.ToTip:
                Hover.Clear();
                Focus.OnTip = true;
                break;
            case KeyboardAction.FromTip:
                Focus.OnTip = false;
                Rehover();
                break;
            case KeyboardAction.CloseTip:
                CloseTip();
                break;
        }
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

    /// <summary>Where <paramref name="item"/>'s menu opens: its bottom-left corner on the window, physical px.</summary>
    (int X, int Y)? MenuPoint(PrintItem item)
    {
        var index = _board.Row.IndexOf(item);
        if (_board.Frame is not { } frame || index < 0 || index >= _board.Row.Current.Count)
        {
            return null;
        }
        return _board.Row.Current.MenuPoint(index, _board.Input.Sight.Scroller.Position, frame.Place.LogicalWidth, frame.Place.Scale);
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
