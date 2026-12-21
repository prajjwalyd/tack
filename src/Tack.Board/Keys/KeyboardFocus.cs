using Tack.Board.Feedback;
using Tack.Board.Prints;

namespace Tack.Board.Keys;

/// <summary>
/// The keyboard's roving focus, as the XAML board's: one print at a time is
/// the row's focus and its selection or, with none, the board itself (an
/// empty board rings its hint card); while the tip shows, the focus can also
/// be on its close button, the print staying the selection. The focus wears
/// the ring only while the keyboard drives. The focused print keeps its
/// visuals wherever the row is, and the focus is remembered across tucks.
/// UI thread only.
/// </summary>
sealed class KeyboardFocus(BoardContext board, TipSlip tip)
{
    string? _id;
    bool _ringed;
    bool _onTip;

    /// <summary>The selection moved from one print (or none) to another (or none).</summary>
    public event Action<PrintItem?, PrintItem?>? SelectionMoved;

    /// <summary>Where the keyboard is moved: a print, the board, or the tip's close button.</summary>
    public event Action? Moved;

    /// <summary>The focused print, while it is in the row (not leaving).</summary>
    public PrintItem? Item => _id is { } id ? board.Row.Find(id) : null;

    /// <summary>Whether <paramref name="item"/> holds the focus, leaving or not.</summary>
    public bool Holds(PrintItem item) => item.Id == _id;

    /// <summary>Whether the focus ring shows: the keyboard is driving.</summary>
    public bool Ringed
    {
        get => _ringed;
        set
        {
            _ringed = value;
            Ring();
        }
    }

    /// <summary>The focus is on the tip's close button (only while the tip shows).</summary>
    public bool OnTip
    {
        get => _onTip && tip.Shows;
        set
        {
            var on = value && tip.Shows;
            if (on == _onTip)
            {
                return;
            }
            _onTip = on;
            Ring();
            Moved?.Invoke();
        }
    }

    /// <summary>Moves the focus to <paramref name="item"/>, or to the board itself (null), off the tip.</summary>
    public void Rove(PrintItem? item)
    {
        var old = _id is { } id ? board.Row.Find(id) : null;
        if (old?.View is { } was && old != item)
        {
            was.Ring.Show(false, board.Theme());
        }
        _id = item?.Id;
        _onTip = false;
        if (item is not null)
        {
            // The keyboard's print has visuals wherever the row is.
            board.Wake(item);
        }
        Ring();
        if (old != item)
        {
            SelectionMoved?.Invoke(old, item);
        }
        Moved?.Invoke();
    }

    /// <summary><paramref name="item"/> got new visuals: its ring goes back on if it has the focus.</summary>
    public void Woke(PrintItem item)
    {
        if (Holds(item))
        {
            Ring();
        }
    }

    /// <summary>The ring goes where the focus is, and nowhere else.</summary>
    public void Ring()
    {
        var item = Item;
        var onTip = OnTip;
        var theme = board.Theme();
        item?.View?.Ring.Show(_ringed && !onTip, theme);
        board.Frame?.Hint.SetRinged(_ringed && item is null && !onTip, theme);
        tip.SetFocused(_ringed && onTip);
    }
}
