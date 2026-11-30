using System.Numerics;
using Tack.Board.Theme;
using Tack.Core.Pinboard;
using Windows.UI.Composition;

namespace Tack.Board.Prints;

/// <summary>
/// A print's pin, as the XAML board's: a glossy domed plastic head in its
/// colour with a small falling shadow, its contact shadow where it meets the
/// paper, and over it a polished brass head for a kept print, the whole pin a
/// little larger. The heads and shadows are baked pictures, which come with
/// the devices (pins keep their colours in high contrast). The brass's glint
/// only runs as a print is kept, so it waits for the motions.
/// </summary>
sealed class PinVisual
{
    /// <summary>Each baked pin picture is this square, with the head's centre at (<see cref="CellX"/>, <see cref="CellY"/>).</summary>
    const float Cell = 28;
    const float CellX = 14;
    const float CellY = 12;
    const float Pin = (float)BoardMetrics.PinSize;

    /// <summary>The contact shadow's opacity at rest.</summary>
    const float ShadowOpacity = 0.9f;

    readonly CompositionSurfaceBrush _shadow;
    readonly CompositionSurfaceBrush _head;
    readonly CompositionSurfaceBrush _brass;
    readonly SpriteVisual _brassSprite;
    readonly ContainerVisual _body;

    public PinVisual(Compositor compositor)
    {
        Visual = compositor.CreateContainerVisual();
        Visual.Size = new Vector2(Pin);
        _body = compositor.CreateContainerVisual();
        _body.Size = new Vector2(Pin);
        _body.CenterPoint = new Vector3(Pin / 2, Pin / 2, 0);
        Visual.Children.InsertAtTop(_body);
        _shadow = Piece(compositor, out var shadow);
        shadow.Opacity = ShadowOpacity;
        _head = Piece(compositor, out _);
        _brass = Piece(compositor, out _brassSprite);
    }

    /// <summary>The pin, the head's size; placed with its centre on the print's pin point.</summary>
    public ContainerVisual Visual { get; }

    /// <summary>Kept: the brass head shows and the pin is larger.</summary>
    public void SetKept(bool kept)
    {
        _brassSprite.Opacity = kept ? 1 : 0;
        var s = kept ? (float)BoardMetrics.KeptPinScale : 1;
        _body.Scale = new Vector3(s, s, 1);
    }

    /// <summary>Draws the pin in <paramref name="color"/> from <paramref name="painting"/>'s art, or nothing without it.</summary>
    public void Show(PinColor color, Painting? painting)
    {
        _head.Surface = painting?.Themed(BoardTheme.PinName(color));
        _shadow.Surface = painting?.Themed("pin-shadow");
        _brass.Surface = painting?.Themed("brass");
    }

    CompositionSurfaceBrush Piece(Compositor compositor, out SpriteVisual sprite)
    {
        var brush = compositor.CreateSurfaceBrush();
        brush.Stretch = CompositionStretch.Fill;
        sprite = compositor.CreateSpriteVisual();
        sprite.Brush = brush;
        sprite.Size = new Vector2(Cell);
        sprite.Offset = new Vector3(Pin / 2 - CellX, Pin / 2 - CellY, 0);
        _body.Children.InsertAtTop(sprite);
        return brush;
    }
}
