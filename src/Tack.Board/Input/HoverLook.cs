using Tack.Board.Prints;
using Tack.Core.Geometry;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Words;
using Tack.Core.Threading;

namespace Tack.Board.Input;

/// <summary>
/// The hover look, on one print at a time: never on the print being dragged out
/// or while the row scrolls. The hovered print rises over its neighbours, leans
/// toward the pointer, and shows its age under it, kept fresh while it shows
/// (just after each minute of its age under an hour, else every five minutes:
/// one one-shot timer, for the hovered print only). The last caption's picture
/// is kept beside the new one, so a quick move on never blanks it as it fades.
/// It remembers where the pointer last was, so a print that comes under a
/// still pointer (a scroll settling) can be hovered without the pointer
/// moving. UI thread only.
/// </summary>
sealed class HoverLook(BoardSight sight, IUiQueue ui)
{
    IUiTimer? _refresh;
    PrintItem? _captioned;
    PrintItem? _fading;
    (double X, double Y)? _pointer;
    bool _holding;

    /// <summary>Where the pointer last was over the board, logical px; null once it left.</summary>
    public (double X, double Y)? Pointer
    {
        get => _pointer;
        set
        {
            var came = value is not null && _pointer is null;
            var went = value is null && _pointer is not null;
            _pointer = value;
            if (came || went)
            {
                Over?.Invoke(came);
            }
        }
    }

    /// <summary>The pointer came onto the board (true) or left it.</summary>
    public event Action<bool>? Over;

    /// <summary>The row is scrolling under the pointer: nothing is hovered until it settles.</summary>
    public bool Scrolling { get; set; }

    /// <summary>A press or a button is held: the hover stays where it is.</summary>
    public bool Holding
    {
        get => _holding;
        set
        {
            if (value != _holding)
            {
                _holding = value;
                HoldingChanged?.Invoke(value);
            }
        }
    }

    /// <summary>A press or a button started (true) or stopped being held: the breeze waits for it.</summary>
    public event Action<bool>? HoldingChanged;

    /// <summary>A print took the hover look: the breeze leaves it alone.</summary>
    public event Action<PrintItem>? Hovering;

    public PrintItem? Hovered => sight.Hovered;

    /// <summary>Gives <paramref name="item"/> the hover look, taking it from any other print.</summary>
    public void Set(PrintItem item)
    {
        if (sight.DraggingId == item.Id || Scrolling || sight.Hovered == item)
        {
            return;
        }
        Clear();
        sight.Hovered = item;
        // It rises over its neighbours.
        item.View?.SetHover(true);
        Hovering?.Invoke(item);
        Caption(item);
    }

    /// <summary><paramref name="item"/> loses the hover look, if it has it.</summary>
    public void Leave(PrintItem item)
    {
        if (sight.Hovered == item)
        {
            Clear();
        }
    }

    /// <summary>Nothing is hovered any more.</summary>
    public void Clear()
    {
        _refresh?.Stop();
        _refresh = null;
        if (sight.Hovered is not { } item)
        {
            return;
        }
        sight.Hovered = null;
        item.View?.SetHover(false);
    }

    /// <summary>The pointer is at (<paramref name="x"/>, <paramref name="y"/>) in <paramref name="item"/>'s slot: the hovered print leans toward it.</summary>
    public void Lean(PrintItem item, double x, double y)
    {
        if (sight.Hovered != item || Holding || sight.Reduced)
        {
            return;
        }
        // Relative to the slot, which the lean never moves: a steady frame for the whole hover.
        var lean = HoverLean.At(new LogicalRect(0, 0, item.W, item.H), x, y);
        item.View?.Lean(lean.Nx, lean.Ny);
    }

    /// <summary>Hovers whatever print is under the still pointer now, unless a press is held.</summary>
    public void Rehover()
    {
        if (Pointer is { } at && !Holding && sight.Revealed && sight.ItemOf(sight.Hit(at.X, at.Y)) is { } item)
        {
            Set(item);
            Lean(item, at.X, at.Y);
        }
    }

    /// <summary>The row was laid out again (a print kept, unpinned or added): the hover follows whatever is under the still pointer now.</summary>
    public void Relaid()
    {
        if (Holding || Scrolling || Pointer is not { } at || !sight.Revealed)
        {
            return;
        }
        var hit = sight.Hit(at.X, at.Y);
        if (sight.ItemOf(hit) is not { } item)
        {
            Clear();
            return;
        }
        Set(item);
        Lean(item, hit.X, hit.Y);
    }

    /// <summary>A print left the board: its caption goes with it.</summary>
    public void Forget(PrintItem item)
    {
        Leave(item);
        if (_captioned == item)
        {
            _captioned = null;
        }
        if (_fading == item)
        {
            _fading = null;
        }
    }

    /// <summary>Shows the hovered print's age, and refreshes it when its words next change.</summary>
    void Caption(PrintItem item)
    {
        if (item.View is not { } view || sight.Painting() is not { } painting || !sight.Revealed)
        {
            return;
        }
        if (_captioned != item)
        {
            // Two captions' pictures are kept: the one fading out on the print just left, and this one.
            if (_fading != item)
            {
                _fading?.View?.Caption.Release();
            }
            (_fading, _captioned) = (_captioned, item);
        }
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var line = item.Print.Note?.Link is { } link ? Drawing.Address.WithBreaks(link) : null;
        view.Caption.Show(Age.Caption(item.Print.PinnedAt, now), line, painting);
        var (x, y) = sight.InSlot(item, 0, 0);
        view.Caption.Sharpen(-x, -y, painting.Scale, sight.Frame!.Buttons.CaptionRoom);
        _refresh?.Stop();
        _refresh = ui.CreateTimer(TimeSpan.FromMilliseconds(Age.RefreshMs(item.Print.PinnedAt, now)), () =>
        {
            _refresh = null;
            if (sight.Hovered == item)
            {
                Caption(item);
            }
        });
        _refresh.Start();
    }
}
