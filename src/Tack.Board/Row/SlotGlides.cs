using System.Diagnostics;
using Tack.Board.Motion;
using Tack.Board.Prints;
using Tack.Core.Pinboard.Motion;

namespace Tack.Board.Row;

/// <summary>
/// Puts each print's slot in its place in the row, gliding it there on the
/// layout spring, as the XAML board's slot glides: the slot rests at its new
/// place at once, so the pointer finds it exactly where it will rest, and its
/// offset starts the distance back to where it was seen and glides to the
/// new place. A glide that is retargeted carries on from where it is. UI thread only.
/// </summary>
sealed class SlotGlides(Keyframer keyframer)
{
    /// <summary>A glide running on a slot: its starting offset, when it started and how long it runs.</summary>
    sealed record Glide(double From, long Started, double Ms);

    readonly Dictionary<PrintItem, Glide> _glides = [];

    /// <summary>
    /// Places <paramref name="item"/>'s visuals at its place, from
    /// <paramref name="fromX"/> where it was: gliding over <paramref name="glideMs"/>,
    /// or at once for null.
    /// </summary>
    public void Place(PrintItem item, double fromX, double? glideMs)
    {
        if (item.View is not { } view)
        {
            _glides.Remove(item);
            return;
        }
        view.PlaceAt(item.X, item.Y);
        if (fromX == item.X)
        {
            return;
        }
        if (glideMs is not { } ms)
        {
            Stop(item);
            return;
        }
        // Still seen where it was: its old place plus whatever is left of a glide on the way there.
        var offset = RowMotions.Start(Offset(item), fromX, item.X);
        _glides[item] = new Glide(offset, Stopwatch.GetTimestamp(), ms);
        keyframer.Play(RowMotions.Glide(offset, ms).Sample(), view.Slot, () => _glides.Remove(item));
    }

    /// <summary>
    /// A slot held off its place (a print carried along the row) is let go,
    /// <paramref name="fromX"/> where it is seen: it glides to its place from
    /// there over <paramref name="glideMs"/>, or is put there at once for null.
    /// </summary>
    public void Let(PrintItem item, double fromX, double? glideMs)
    {
        // Whatever glide was noted while it was held never played.
        _glides.Remove(item);
        if (glideMs is null && item.View is { } view)
        {
            view.PlaceAt(item.X, item.Y);
            keyframer.Set(view.Slot, Channel.X, 0);
            return;
        }
        Place(item, fromX, glideMs);
    }

    /// <summary>Puts every slot still gliding straight in its place (the motions were cancelled).</summary>
    public void Settle()
    {
        foreach (var item in _glides.Keys.ToArray())
        {
            Stop(item);
        }
    }

    /// <summary>The print left the row, or lost its visuals.</summary>
    public void Forget(PrintItem item) => _glides.Remove(item);

    void Stop(PrintItem item)
    {
        if (_glides.Remove(item) && item.View is { } view)
        {
            keyframer.Set(view.Slot, Channel.X, 0);
        }
    }

    /// <summary>How far from its place the slot is now, by the glide's own curve.</summary>
    double Offset(PrintItem item)
    {
        return _glides.TryGetValue(item, out var glide)
            ? RowMotions.Left(glide.From, Stopwatch.GetElapsedTime(glide.Started).TotalMilliseconds, glide.Ms)
            : 0;
    }
}
