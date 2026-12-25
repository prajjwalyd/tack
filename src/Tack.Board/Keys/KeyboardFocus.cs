using Tack.Board.Feedback;
using Tack.Board.Prints;
using Tack.Core.Pinboard.Input;

namespace Tack.Board.Keys;

/// <summary>
/// The keyboard's roving focus: one print at a time is the row's focus and its
/// selection or, with none, the board itself (an empty board rings its hint
/// card); the focus can also be on a button that shows (<see cref="KeyStop"/>:
/// the tip's close, the broom, the notice's Undo), the print staying the
/// selection. The focus wears the ring only while the keyboard drives. The
/// focused print keeps its visuals wherever the row is, and the focus is
/// remembered across tucks. UI thread only.
/// </summary>
sealed class KeyboardFocus(BoardContext board, TipSlip tip, NoticeSlip notice)
{
    string? _id;
    bool _ringed;
    KeyStop _stop;

    /// <summary>The selection moved from one print (or none) to another (or none).</summary>
    public event Action<PrintItem?, PrintItem?>? SelectionMoved;

    /// <summary>Where the keyboard is moved: a print, the board, or a button.</summary>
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

    /// <summary>Where the focus is: the row, or a button while it shows.</summary>
    public KeyStop Stop
    {
        get => Showing(_stop) ? _stop : KeyStop.Row;
        set
        {
            var stop = Showing(value) ? value : KeyStop.Row;
            if (stop == _stop)
            {
                return;
            }
            _stop = stop;
            Ring();
            Moved?.Invoke();
        }
    }

    /// <summary><paramref name="stop"/> went away (the tip closed, Undo's time ran out): a focus on it goes back to the row.</summary>
    public void Leave(KeyStop stop)
    {
        if (_stop == stop)
        {
            _stop = KeyStop.Row;
            Ring();
            Moved?.Invoke();
        }
    }

    /// <summary>The buttons the keyboard can be on now, beside the row.</summary>
    public IReadOnlyCollection<KeyStop> Shown =>
        [.. new[] { KeyStop.Tip, KeyStop.Update, KeyStop.Clear, KeyStop.Undo }.Where(Showing)];

    /// <summary>Moves the focus to <paramref name="item"/>, or to the board itself (null), off any button.</summary>
    public void Rove(PrintItem? item)
    {
        var old = _id is { } id ? board.Row.Find(id) : null;
        if (old?.View is { } was && old != item)
        {
            was.Ring.Show(false, board.Theme());
        }
        _id = item?.Id;
        _stop = KeyStop.Row;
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
        var stop = Stop;
        var theme = board.Theme();
        var onRow = _ringed && stop == KeyStop.Row;
        item?.View?.Ring.Show(onRow, theme);
        board.Frame?.Hint.SetRinged(onRow && item is null, theme);
        tip.SetFocused(_ringed && stop == KeyStop.Tip);
        board.Frame?.Buttons.Update.SetFocused(_ringed && stop == KeyStop.Update);
        board.Frame?.Buttons.Broom.SetFocused(_ringed && stop == KeyStop.Clear);
        notice.SetUndoFocused(_ringed && stop == KeyStop.Undo);
    }

    bool Showing(KeyStop stop) => stop switch
    {
        KeyStop.Tip => tip.Shows,
        KeyStop.Update => board.Revealed && board.Frame?.Buttons.Update.Shown == true,
        KeyStop.Clear => board.Revealed && board.Frame?.Buttons.Broom.Shown == true,
        KeyStop.Undo => notice.OffersUndo,
        _ => true,
    };
}
