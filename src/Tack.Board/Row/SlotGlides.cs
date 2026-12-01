using System.Diagnostics;
using Tack.Board.Motion;
using Tack.Board.Prints;
using Tack.Core.Pinboard.Motion;

namespace Tack.Board.Row;

/// <summary>
/// Puts each print's slot in its place in the row, gliding it there on the
/// layout spring, as the XAML board's slot glides: the slot moves to its new
/// place at once, so the pointer finds it exactly where it will rest, and its
/// translation starts at the distance back to where it was seen and glides
/// to 0. A glide that is retargeted carries on from where it is. UI thread only.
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
        var offset = Offset(item) + fromX - item.X;
        var motion = new Timeline(ms)
            .Key(0, new Pose { X = offset }, Spring.Layout.Easing)
            .Key(1, new Pose { X = 0 })
            .Sample();
        _glides[item] = new Glide(offset, Stopwatch.GetTimestamp(), ms);
        keyframer.Play(motion, view.Slot, () => _glides.Remove(item));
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
        if (!_glides.TryGetValue(item, out var glide))
        {
            return 0;
        }
        var t = Stopwatch.GetElapsedTime(glide.Started).TotalMilliseconds / glide.Ms;
        return t >= 1 ? 0 : glide.From * (1 - Spring.Layout.Easing.At(Math.Max(0, t)));
    }
}
