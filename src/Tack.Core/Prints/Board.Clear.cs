namespace Tack.Core.Prints;

public sealed partial class Board
{
    /// <summary>Removes unkept prints immediately; their files remain pending until the batch is resolved.</summary>
    public ClearedPrints ClearUnkept()
    {
        var prints = _prints.Where(p => !p.Kept).ToArray();
        _prints.RemoveAll(p => !p.Kept);
        return new ClearedPrints(prints);
    }

    /// <summary>Restores cleared prints with their identities and timestamps, skipping files already repinned.</summary>
    public IReadOnlyList<Print> Restore(IEnumerable<Print> prints)
    {
        var restored = new List<Print>();
        foreach (var print in prints)
        {
            if (Find(print.Id) is not null || FindPath(print.Path) is not null)
            {
                continue;
            }
            _prints.Add(print);
            restored.Add(print);
        }
        Arrange();
        return restored;
    }

}
