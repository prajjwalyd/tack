using System.Numerics;
using System.Runtime.CompilerServices;
using Tack.Core.Pinboard.Motion;
using Windows.UI.Composition;

namespace Tack.Board.Motion;

/// <summary>
/// Where each layer moved on X or Y rests, and the X and Y it was last left
/// at. The board's motions move a layer's offset, so a motion's X and Y are
/// added to its rest place, as XAML's Translation added to the offset that
/// placed the element (a raw composition visual has no Translation). A layer
/// is first seen resting at the offset it was given; after that it is placed
/// only through <see cref="Keyframer.Place"/>. Forgotten with its layer.
/// </summary>
sealed class LayerPlaces
{
    /// <summary>One layer's rest place, its X and Y from it, and whether a motion ever moved it.</summary>
    sealed class Place(Vector2 rest)
    {
        public Vector2 Rest = rest;
        public Vector2 Held;
        public bool Moved;
    }

    readonly ConditionalWeakTable<Visual, Place> _places = new();

    /// <summary>Where <paramref name="visual"/> rests on <paramref name="channel"/> (X or Y).</summary>
    public float Rest(Visual visual, Channel channel) => Pick(Of(visual).Rest, channel);

    /// <summary>The X or Y <paramref name="visual"/> was last left at, from its rest place.</summary>
    public float Held(Visual visual, Channel channel) => Pick(Of(visual).Held, channel);

    /// <summary>Whether a motion ever moved <paramref name="visual"/>'s offset (it may still hold it).</summary>
    public bool Moved(Visual visual) => Of(visual).Moved;

    /// <summary><paramref name="visual"/> now rests at <paramref name="rest"/>; true if that is a new place.</summary>
    public bool Rests(Visual visual, Vector2 rest)
    {
        var place = Of(visual);
        if (place.Rest == rest)
        {
            return false;
        }
        place.Rest = rest;
        return true;
    }

    /// <summary><paramref name="visual"/> is left at <paramref name="value"/> on <paramref name="channel"/>, by a motion when <paramref name="moved"/>.</summary>
    public void Leave(Visual visual, Channel channel, double value, bool moved)
    {
        var place = Of(visual);
        place.Held = channel == Channel.X ? place.Held with { X = (float)value } : place.Held with { Y = (float)value };
        place.Moved |= moved;
    }

    /// <summary>The offset that puts <paramref name="visual"/> at its rest place plus what it is left at.</summary>
    public Vector3 Offset(Visual visual)
    {
        var place = Of(visual);
        return new Vector3(place.Rest + place.Held, visual.Offset.Z);
    }

    Place Of(Visual visual) => _places.GetValue(visual, v => new Place(new Vector2(v.Offset.X, v.Offset.Y)));

    static float Pick(Vector2 at, Channel channel) => channel == Channel.X ? at.X : at.Y;
}
