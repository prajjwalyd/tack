using Tack.Core.Pinboard.Layout;
using Windows.UI.Composition;

namespace Tack.Board.Row;

/// <summary>
/// The order of the prints' slots on the row's track, as the XAML board's
/// z-indexes: a leaving print over an arriving one, over the hovered one,
/// over one lifted by a reorder, over the rest (<see cref="SlotRank"/>).
/// The compositor draws children in order, so a slot whose rank changes is
/// moved to just under the first slot ranked above it. UI thread only.
/// </summary>
sealed class TrackStack(ContainerVisual track)
{
    readonly Dictionary<Visual, int> _ranks = [];

    /// <summary>Puts a new slot on the track at <paramref name="rank"/>.</summary>
    public void Add(Visual slot, int rank = SlotRank.Rest)
    {
        _ranks[slot] = rank;
        Insert(slot, rank);
    }

    /// <summary>Moves <paramref name="slot"/> among the others for its new <paramref name="rank"/>.</summary>
    public void Set(Visual slot, int rank)
    {
        if (!_ranks.TryGetValue(slot, out var was))
        {
            return;
        }
        // Raised again at the same rank, it still goes over its equals: the last hovered or arriving is on top.
        if (was == rank && rank == SlotRank.Rest)
        {
            return;
        }
        _ranks[slot] = rank;
        track.Children.Remove(slot);
        Insert(slot, rank);
    }

    public void Remove(Visual slot)
    {
        if (_ranks.Remove(slot))
        {
            track.Children.Remove(slot);
        }
    }

    void Insert(Visual slot, int rank)
    {
        foreach (var child in track.Children)
        {
            if (_ranks.TryGetValue(child, out var other) && other > rank)
            {
                track.Children.InsertBelow(slot, child);
                return;
            }
        }
        track.Children.InsertAtTop(slot);
    }
}
