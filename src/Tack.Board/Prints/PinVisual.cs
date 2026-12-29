using System.Numerics;
using Tack.Board.Theme;
using Tack.Core.Pinboard;
using Windows.UI.Composition;

namespace Tack.Board.Prints;

/// <summary>
/// A print's pin: a glossy domed plastic head in its colour with a small
/// falling shadow, its contact shadow where it meets the paper, and over it a
/// polished brass head for a kept print, the whole pin a little larger. The
/// heads and shadows are baked pictures, which come with the devices (pins keep
/// their colours in high contrast). The print's looks move the kept ones.
/// </summary>
sealed class PinVisual
{
    /// <summary>Each baked pin picture is this square, with the head's centre at (<see cref="CellX"/>, <see cref="CellY"/>).</summary>
    const float Cell = 28;
    const float CellX = 14;
    const float CellY = 12;
    const float Pin = (float)BoardMetrics.PinSize;

    /// <summary>The contact shadow's opacity at rest; the pin-on's dimple ends there.</summary>
    public const float ShadowOpacity = 0.9f;

    readonly CompositionSurfaceBrush _shadow;
    readonly CompositionSurfaceBrush _head;
    readonly CompositionSurfaceBrush _brass;

    public PinVisual(Compositor compositor)
    {
        Visual = compositor.CreateContainerVisual();
        Visual.Size = new Vector2(Pin);
        // The pin-on drives it in and the fall pops it out: it moves, turns and scales about its own centre.
        Visual.CenterPoint = new Vector3(Pin / 2, Pin / 2, 0);
        Body = compositor.CreateContainerVisual();
        Body.Size = new Vector2(Pin);
        Body.CenterPoint = new Vector3(Pin / 2, Pin / 2, 0);
        Visual.Children.InsertAtTop(Body);
        _shadow = Piece(compositor, Body, out var shadow);
        shadow.Opacity = ShadowOpacity;
        shadow.CenterPoint = new Vector3(CellX, CellY, 0);
        Shadow = shadow;
        _head = Piece(compositor, Body, out _);
        _brass = Piece(compositor, Body, out var brass);
        brass.Opacity = 0;
        Brass = brass;
    }

    /// <summary>The pin, the head's size; placed by <see cref="At"/>.</summary>
    public ContainerVisual Visual { get; }

    /// <summary>Everything in the pin, larger while kept.</summary>
    public ContainerVisual Body { get; }

    /// <summary>The brass head, shown while kept.</summary>
    public SpriteVisual Brass { get; }

    /// <summary>The contact shadow where the pin meets the paper, at <see cref="ShadowOpacity"/> at rest; it spreads as the pin goes in.</summary>
    public SpriteVisual Shadow { get; }

    /// <summary>Draws the pin in <paramref name="color"/> from <paramref name="painting"/>'s art, or nothing without it.</summary>
    public void Show(PinColor color, Painting? painting)
    {
        _head.Surface = painting?.Themed(BoardTheme.PinName(color));
        _shadow.Surface = painting?.Themed("pin-shadow");
        _brass.Surface = painting?.Themed("brass");
    }

    /// <summary>Where <see cref="Visual"/> goes on a card <paramref name="width"/> wide: the pin's centre in the card's middle, <paramref name="y"/> down it.</summary>
    public static Vector3 At(double width, double y) => new((float)((width - Pin) / 2), (float)(y - Pin / 2), 0);

    static CompositionSurfaceBrush Piece(Compositor compositor, ContainerVisual parent, out SpriteVisual sprite)
    {
        var brush = compositor.CreateSurfaceBrush();
        brush.Stretch = CompositionStretch.Fill;
        sprite = compositor.CreateSpriteVisual();
        sprite.Brush = brush;
        sprite.Size = new Vector2(Cell);
        sprite.Offset = new Vector3(Pin / 2 - CellX, Pin / 2 - CellY, 0);
        parent.Children.InsertAtTop(sprite);
        return brush;
    }
}
