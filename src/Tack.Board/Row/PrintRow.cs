using Tack.Board.Prints;
using Tack.Core.Pinboard.Layout;
using Tack.Core.Prints;

namespace Tack.Board.Row;

/// <summary>
/// The row as numbers, as the XAML board keeps it: each print's tilt and pin
/// colour (chosen once, when it arrives), its size, and its place from Core's
/// <see cref="RowLayout"/>: one row, kept prints first, the board as wide as
/// the row up to the window less its sides, prints placed from the board's
/// centre. It changes as the app's feed says (a print added, gone, changed,
/// a new order); a print leaving is out of the row at once, though its
/// visuals stay until it has gone. Where it is scrolled to is the scroller's
/// to say. No visuals: see <see cref="PrintViews"/>.
/// </summary>
sealed class PrintRow(Random random)
{
    readonly List<PrintItem> _items = [];

    /// <summary>A print is carried along the row: the pins keep their colours until it is let go.</summary>
    bool _pinsHeld;

    /// <summary>The prints in row order, none leaving.</summary>
    public IReadOnlyList<PrintItem> Items => _items;

    /// <summary>The row as last laid out.</summary>
    public RowLayout Current { get; private set; } = new([], 0);

    /// <summary>Where the row is scrolled to, logical px from its start.</summary>
    public double Scroll { get; set; }

    /// <summary>How many prints at the row's start are kept: where a new unkept print goes.</summary>
    public int KeptCount => _items.Count(item => item.Print.Kept);

    /// <summary>How many prints are not kept: what the broom would clear.</summary>
    public int UnkeptCount => _items.Count - KeptCount;

    /// <summary>
    /// A new print's item, with a resting tilt either way and a pin colour
    /// from its id: at the row's end (<paramref name="append"/>, the prints
    /// the app already had), else after the kept prints, as a new print goes.
    /// A print Undo brings back keeps the tilt and pin colour it had (<paramref name="look"/>).
    /// </summary>
    public PrintItem Add(Print print, bool append, (double Tilt, Core.Pinboard.PinColor Color)? look = null)
    {
        var item = look is { } had
            ? new PrintItem(print) { Tilt = had.Tilt, PinColor = had.Color, Settled = true }
            : new PrintItem(print) { Tilt = Tilt.Next(random), PinColor = PinPalette.ColorFor(print.Id) };
        Measure(item);
        _items.Insert(append ? _items.Count : KeptCount, item);
        return item;
    }

    /// <summary>Takes the print out of the row, as leaving; null if it is not in it.</summary>
    public PrintItem? Remove(string id)
    {
        if (Find(id) is not { } item)
        {
            return null;
        }
        _items.Remove(item);
        item.Leaving = true;
        return item;
    }

    /// <summary>The print's new copy; true if its size changed, so the row is laid out again.</summary>
    public bool Update(PrintItem item, Print print)
    {
        var old = item.Print;
        item.Print = print;
        if (old.Kind == print.Kind && old.Width == print.Width && old.Height == print.Height)
        {
            return false;
        }
        Measure(item);
        return true;
    }

    /// <summary>The app's new order (<see cref="RowOrder.Merge"/>): false if nothing moved.</summary>
    public bool Order(IReadOnlyList<string> ids)
    {
        var current = _items.Select(item => item.Id).ToList();
        var next = RowOrder.Merge(current, ids, id => Find(id) is not null);
        if (next.SequenceEqual(current))
        {
            return false;
        }
        var byId = _items.ToDictionary(item => item.Id);
        _items.Clear();
        _items.AddRange(next.Select(id => byId[id]));
        return true;
    }

    /// <summary>The first and last place of <paramref name="item"/>'s group, which it never leaves: the kept prints, or the rest.</summary>
    public (int First, int Last) GroupOf(PrintItem item) => RowPlaces.Group(KeptCount, _items.Count, IndexOf(item));

    /// <summary>Moves <paramref name="item"/> to <paramref name="index"/>, as far as its group goes; laid out by the caller.</summary>
    public void Move(PrintItem item, int index)
    {
        var (first, last) = GroupOf(item);
        if (_items.Remove(item))
        {
            _items.Insert(Math.Clamp(index, first, last), item);
        }
    }

    /// <summary>
    /// A print is carried along the row: no pin changes colour as prints pass
    /// each other, since the order is not settled until it is let go.
    /// </summary>
    public void HoldPins() => _pinsHeld = true;

    /// <summary>The carry is over: any clash its new order made is settled now (<see cref="Yield"/>).</summary>
    public void ReleasePins()
    {
        _pinsHeld = false;
        FixPinColors();
    }

    /// <summary>
    /// <paramref name="item"/> was moved by hand: on its next clash with a
    /// neighbour its pin is the one that changes, so every other print keeps
    /// the colour it had.
    /// </summary>
    public static void Yield(PrintItem item) => item.Settled = false;

    /// <summary>Lays the row out in a window <paramref name="window"/> wide (logical px).</summary>
    public void Layout(double window)
    {
        Current = new RowLayout([.. _items.Select(item => new RowEntry(item.W, item.H, item.Print.Kept))], window);
        for (var i = 0; i < _items.Count; i++)
        {
            (_items[i].X, _items[i].Y) = (Current.X[i], RowLayout.Y);
        }
        if (!_pinsHeld)
        {
            FixPinColors();
        }
        Scroll = Current.Clamp(Scroll);
    }

    /// <summary>
    /// The prints within <paramref name="share"/> of the board's width of the
    /// view, and of the view at <paramref name="heading"/> and anywhere between
    /// (a glide on its way there).
    /// </summary>
    public IEnumerable<PrintItem> Near(double share, double? heading = null)
    {
        var to = heading ?? Scroll;
        var margin = Current.BoardWidth * share + Math.Abs(to - Scroll) / 2;
        var middle = (Scroll + to) / 2;
        return _items.Take(Current.Count).Where((_, index) => Current.InView(index, middle, margin));
    }

    /// <summary>The place of <paramref name="item"/> in the row, or -1.</summary>
    public int IndexOf(PrintItem item) => _items.IndexOf(item);

    /// <summary>The print with id <paramref name="id"/>, if it is in the row.</summary>
    public PrintItem? Find(string id) => _items.FirstOrDefault(item => item.Id == id);

    /// <summary>A print's size: a note is one size, and a file's card; a photo fits 160 by 100, plus its paper border.</summary>
    static void Measure(PrintItem item) =>
        (item.W, item.H) = PrintSize.Of(item.Print.Kind, item.Print.Width, item.Print.Height);

    /// <summary>Neighbouring unkept pins never share a colour; on a clash the newer print, or the one moved by hand, changes.</summary>
    void FixPinColors()
    {
        var colors = PinPalette.Fix([.. _items.Select(item => new PinSlot(item.PinColor, item.Print.Kept, item.Settled))]);
        for (var i = 0; i < _items.Count; i++)
        {
            if (_items[i].PinColor != colors[i])
            {
                _items[i].PinColor = colors[i];
                _items[i].View?.SetPinColor(colors[i]);
            }
            _items[i].Settled = true;
        }
    }
}
