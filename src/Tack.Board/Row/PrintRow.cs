using Tack.Board.Prints;
using Tack.Core.Pinboard.Layout;
using Tack.Core.Prints;

namespace Tack.Board.Row;

/// <summary>
/// The row as numbers, as the XAML board keeps it: each print's tilt and pin
/// colour (chosen once, when it arrives), its size, and its place from Core's
/// <see cref="RowLayout"/>: one row, kept prints first, the board as wide as
/// the row up to the window less its sides, prints placed from the board's
/// centre. The row rests where it rests on a reveal; scrolling by the user
/// comes later. No visuals: see <see cref="PrintViews"/>.
/// </summary>
sealed class PrintRow(Random random)
{
    List<PrintItem> _items = [];

    /// <summary>The prints in row order.</summary>
    public IReadOnlyList<PrintItem> Items => _items;

    /// <summary>The row as last laid out.</summary>
    public RowLayout Current { get; private set; } = new([], 0);

    /// <summary>Where the row is scrolled to, logical px from its start.</summary>
    public double Scroll { get; private set; }

    /// <summary>
    /// The app's prints, in row order. Prints already on the board keep their
    /// tilt and pin; the items of prints that went are handed back, so their
    /// visuals can go too.
    /// </summary>
    public List<PrintItem> Set(IReadOnlyList<Print> prints)
    {
        var old = _items.ToDictionary(item => item.Id);
        var next = new List<PrintItem>(prints.Count);
        foreach (var print in prints)
        {
            if (!old.Remove(print.Id, out var item))
            {
                item = new PrintItem(print) { Tilt = Tilt.Next(random), PinColor = PinPalette.ColorFor(print.Id) };
            }
            item.Print = print;
            (item.W, item.H) = PrintSize.Of(print.Kind, print.Width, print.Height);
            next.Add(item);
        }
        _items = next;
        return [.. old.Values];
    }

    /// <summary>Lays the row out in a window <paramref name="window"/> wide (logical px) and rests it where a reveal shows it.</summary>
    public void Layout(double window)
    {
        Current = new RowLayout([.. _items.Select(item => new RowEntry(item.W, item.H, item.Print.Kept))], window);
        for (var i = 0; i < _items.Count; i++)
        {
            (_items[i].X, _items[i].Y) = (Current.X[i], RowLayout.Y);
        }
        FixPinColors();
        Scroll = Current.RestScroll();
    }

    /// <summary>The prints within <paramref name="share"/> of the board's width of the view.</summary>
    public IEnumerable<PrintItem> Near(double share)
    {
        var margin = Current.BoardWidth * share;
        return _items.Take(Current.Count).Where((_, index) => Current.InView(index, Scroll, margin));
    }

    /// <summary>Neighbouring unkept pins never share a colour; on a clash the newer print changes.</summary>
    void FixPinColors()
    {
        var colors = PinPalette.Fix([.. _items.Select(item => new PinSlot(item.PinColor, item.Print.Kept, item.Settled))]);
        for (var i = 0; i < _items.Count; i++)
        {
            _items[i].PinColor = colors[i];
            _items[i].Settled = true;
        }
    }
}
