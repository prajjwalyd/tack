namespace Tack.Core.Prints;

/// <summary>
/// A clear awaiting Undo or recycling. Resolve under the same lock as the board.
/// Only the first resolution has an effect, so late timers cannot delete restored files.
/// </summary>
public sealed class ClearedPrints(IReadOnlyList<Print> prints)
{
    public IReadOnlyList<Print> Prints { get; } = prints;

    public bool Pending { get; private set; } = true;

    /// <summary>Restores the original records, identities, timestamps and row order.</summary>
    public IReadOnlyList<Print> Undo(Board board)
    {
        if (!Pending)
        {
            return [];
        }
        Pending = false;
        return board.Restore(Prints);
    }

    /// <summary>Hands the batch to the owner for recycling exactly once.</summary>
    public IReadOnlyList<Print> Commit()
    {
        if (!Pending)
        {
            return [];
        }
        Pending = false;
        return Prints;
    }
}
