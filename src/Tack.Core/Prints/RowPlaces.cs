namespace Tack.Core.Prints;

/// <summary>
/// Moving a print along the row by hand. Kept prints always lead the row, so
/// a print moves only among its own group: the kept prints, or the rest. Its
/// new place is kept as times (<see cref="Print.PlacedAt"/>): the times its
/// group sorts by are handed round again in the new order, so the row sorts
/// the same way after a restart, and no print's age (when it was pinned) changes.
/// </summary>
public static class RowPlaces
{
    /// <summary>
    /// The first and last place of the group the print at <paramref name="index"/>
    /// is in, in a row of <paramref name="count"/> whose first <paramref name="kept"/> are kept.
    /// </summary>
    public static (int First, int Last) Group(int kept, int count, int index) =>
        index < kept ? (0, kept - 1) : (kept, count - 1);

    /// <summary>
    /// <paramref name="prints"/>, in row order, with the print <paramref name="id"/>
    /// moved to <paramref name="index"/> (as far as its group goes) and its
    /// group's places handed round; null if it is not there or would not move.
    /// </summary>
    public static List<Print>? Move(IReadOnlyList<Print> prints, string id, int index)
    {
        var moved = prints.ToList();
        var from = moved.FindIndex(p => p.Id == id);
        if (from < 0)
        {
            return null;
        }
        var (first, last) = Group(prints.Count(p => p.Kept), prints.Count, from);
        var to = Math.Clamp(index, first, last);
        if (to == from)
        {
            return null;
        }
        moved.RemoveAt(from);
        moved.Insert(to, prints[from]);
        // The row is sorted, so the group's times are in row order already: each place keeps its time.
        for (var i = first; i <= last; i++)
        {
            moved[i] = Placed(moved[i], SortsBy(prints[i]));
        }
        return moved;
    }

    /// <summary>The time <paramref name="print"/> sorts by in its group: where it was moved to, else when it was kept, or pinned.</summary>
    static long SortsBy(Print print) => print.PlacedAt ?? print.KeptAt ?? print.PinnedAt;

    /// <summary><paramref name="print"/> sorting by <paramref name="time"/>, which is only noted if it is not its own.</summary>
    static Print Placed(Print print, long time) =>
        print with { PlacedAt = time == (print.KeptAt ?? print.PinnedAt) ? null : time };
}
