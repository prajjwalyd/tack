using System.Numerics;
using Tack.Board.Chrome;
using Tack.Board.Theme;
using Tack.Core.Pinboard;
using Windows.UI;
using Windows.UI.Composition;

namespace Tack.Board.Prints;

/// <summary>
/// A print's pin, as the XAML board's: a glossy domed plastic head in its
/// colour with a small falling shadow, its contact shadow where it meets the
/// paper, and over it a polished brass head for a kept print, the whole pin a
/// little larger, across which a glint runs (a band clipped to the head,
/// resting hidden to its left). The heads and shadows are baked pictures,
/// which come with the devices (pins keep their colours in high contrast).
/// Kept looks and the glint are moved by the print's looks and motions.
/// </summary>
sealed class PinVisual
{
    /// <summary>Each baked pin picture is this square, with the head's centre at (<see cref="CellX"/>, <see cref="CellY"/>).</summary>
    const float Cell = 28;
    const float CellX = 14;
    const float CellY = 12;
    const float Pin = (float)BoardMetrics.PinSize;

    /// <summary>The glint's band, square around the brass head.</summary>
    public const double GlintSize = 1.8 * Pin;

    /// <summary>The glint rests this far left of the brass, and sweeps to as far right of it.</summary>
    public const double GlintTravel = 0.75 * GlintSize;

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
        Motion.Keyframer.EnableTranslation(Visual);
        Body = compositor.CreateContainerVisual();
        Body.Size = new Vector2(Pin);
        Body.CenterPoint = new Vector3(Pin / 2, Pin / 2, 0);
        Visual.Children.InsertAtTop(Body);
        _shadow = Piece(compositor, Body, out var shadow);
        shadow.Opacity = ShadowOpacity;
        shadow.CenterPoint = new Vector3(CellX, CellY, 0);
        Shadow = shadow;
        _head = Piece(compositor, Body, out _);
        Brass = compositor.CreateContainerVisual();
        Brass.Size = new Vector2(Pin);
        Brass.Opacity = 0;
        Body.Children.InsertAtTop(Brass);
        _brass = Piece(compositor, Brass, out _);
        Glint = GlintBand(compositor, Brass);
    }

    /// <summary>The pin, the head's size; placed with its centre on the print's pin point.</summary>
    public ContainerVisual Visual { get; }

    /// <summary>Everything in the pin, larger while kept.</summary>
    public ContainerVisual Body { get; }

    /// <summary>The brass head and its glint, shown while kept.</summary>
    public ContainerVisual Brass { get; }

    /// <summary>The glint's band inside the brass head, clipped to it.</summary>
    public SpriteVisual Glint { get; }

    /// <summary>The contact shadow where the pin meets the paper, at <see cref="ShadowOpacity"/> at rest; it spreads as the pin goes in.</summary>
    public SpriteVisual Shadow { get; }

    /// <summary>Draws the pin in <paramref name="color"/> from <paramref name="painting"/>'s art, or nothing without it.</summary>
    public void Show(PinColor color, Painting? painting)
    {
        _head.Surface = painting?.Themed(BoardTheme.PinName(color));
        _shadow.Surface = painting?.Themed("pin-shadow");
        _brass.Surface = painting?.Themed("brass");
    }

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

    /// <summary>The glint's band, a bright line at 115 degrees, in a circle the head's size; hidden and resting left.</summary>
    static SpriteVisual GlintBand(Compositor compositor, ContainerVisual brass)
    {
        var clip = compositor.CreateContainerVisual();
        clip.Size = new Vector2(Pin);
        var circle = compositor.CreateEllipseGeometry();
        circle.Center = circle.Radius = new Vector2(Pin / 2);
        clip.Clip = compositor.CreateGeometricClip(circle);
        var size = (float)GlintSize;
        var gradient = AngledGradient.Make(compositor, 115, size, size);
        Gradients.SetStops(gradient, [(0.38, Light(0)), (0.5, Light(0.95)), (0.62, Light(0))]);
        var band = compositor.CreateSpriteVisual();
        band.Brush = gradient;
        band.Size = new Vector2(size);
        band.Offset = new Vector3(-(size - Pin) / 2, -(size - Pin) / 2, 0);
        band.Opacity = 0;
        Motion.Keyframer.EnableTranslation(band);
        band.Properties.InsertVector3("Translation", new Vector3((float)-GlintTravel, 0, 0));
        clip.Children.InsertAtTop(band);
        brass.Children.InsertAtTop(clip);
        return band;
    }

    static Color Light(double a) => Color.FromArgb((byte)Math.Round(a * 255), 255, 252, 235);
}
