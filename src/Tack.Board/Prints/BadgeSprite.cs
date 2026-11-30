using System.Numerics;
using Tack.Board.Drawing;
using Windows.UI.Composition;

namespace Tack.Board.Prints;

/// <summary>
/// The copied check stamped on a print, as the XAML board's badge: a dark
/// smoky disc with a faint light rim and a soft shadow (baked), and a white
/// check; high contrast draws it in the highlight colours. Centred on the
/// card, hidden at rest, scaling about its middle; its motion is played when
/// the app says a print was copied.
/// </summary>
sealed class BadgeSprite
{
    /// <summary>How far the baked disc's shadow reaches past it, px.</summary>
    const float RimMargin = 16;

    readonly CompositionSurfaceBrush _disc;
    readonly CompositionSurfaceBrush _check;

    public BadgeSprite(Compositor compositor)
    {
        var size = (float)SmallPictures.BadgeSize;
        Visual = compositor.CreateContainerVisual();
        Visual.Size = new Vector2(size);
        Visual.CenterPoint = new Vector3(size / 2, size / 2, 0);
        Visual.Opacity = 0;
        _disc = compositor.CreateSurfaceBrush();
        _disc.Stretch = CompositionStretch.Fill;
        var disc = compositor.CreateSpriteVisual();
        disc.Brush = _disc;
        disc.Size = new Vector2(size + 2 * RimMargin);
        disc.Offset = new Vector3(-RimMargin, -RimMargin, 0);
        _check = compositor.CreateSurfaceBrush();
        _check.Stretch = CompositionStretch.Fill;
        var check = compositor.CreateSpriteVisual();
        check.Brush = _check;
        check.Size = new Vector2(size);
        Visual.Children.InsertAtTop(disc);
        Visual.Children.InsertAtTop(check);
    }

    public ContainerVisual Visual { get; }

    /// <summary>Centres it on a card <paramref name="w"/> by <paramref name="h"/>.</summary>
    public void Place(double w, double h) =>
        Visual.Offset = new Vector3((float)((w - SmallPictures.BadgeSize) / 2), (float)((h - SmallPictures.BadgeSize) / 2), 0);

    /// <summary>Draws it from <paramref name="painting"/>'s pictures, or nothing without them.</summary>
    public void Show(Painting? painting)
    {
        _disc.Surface = painting is null || painting.Theme.IsHighContrast ? null : painting.Plain("badge");
        _check.Surface = painting?.Pictures.Check(painting.Theme, painting.Scale);
    }
}
