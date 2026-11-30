using System.Numerics;
using Tack.Board.Drawing;
using Tack.Core.Pinboard.Input;
using Windows.UI.Composition;

namespace Tack.Board.Prints;

/// <summary>
/// One of a print's small round buttons (Keep, unpin), as the XAML board's
/// print button: a baked hairline rim and soft shadow, and over it the pale
/// disc and its icon (<see cref="SmallPictures.Button"/>), which brightens
/// under the pointer (the cross turns red) and shows a kept print's bookmark
/// filled in brass ink. Hidden at rest; its showing and press are the print's
/// looks. It never takes the pointer itself: the board's hit testing finds it.
/// </summary>
sealed class ButtonSprite
{
    /// <summary>How far the baked rim reaches past the disc, px.</summary>
    const float RimMargin = 12;

    readonly bool _unpin;
    readonly CompositionSurfaceBrush _rim;
    readonly CompositionSurfaceBrush _face;
    Painting? _painting;
    bool _over;
    bool _kept;

    public ButtonSprite(Compositor compositor, bool unpin)
    {
        _unpin = unpin;
        var size = (float)BoardHits.ButtonSize;
        Visual = compositor.CreateContainerVisual();
        Visual.Size = new Vector2(size);
        Visual.CenterPoint = new Vector3(size / 2, size / 2, 0);
        Motion.Keyframer.EnableTranslation(Visual);
        _rim = Brush(compositor, out var rim);
        rim.Size = new Vector2(size + 2 * RimMargin);
        rim.Offset = new Vector3(-RimMargin, -RimMargin, 0);
        _face = Brush(compositor, out var face);
        face.Size = new Vector2(size);
        Visual.Children.InsertAtTop(rim);
        Visual.Children.InsertAtTop(face);
    }

    public ContainerVisual Visual { get; }

    /// <summary>Under the pointer: brighter, and the cross red.</summary>
    public bool Over
    {
        get => _over;
        set
        {
            if (value != _over)
            {
                _over = value;
                Paint();
            }
        }
    }

    /// <summary>A kept print's Keep button: brass ink, the bookmark filled.</summary>
    public void SetKept(bool kept)
    {
        _kept = kept;
        Paint();
    }

    /// <summary>Draws it from <paramref name="painting"/>'s pictures, or nothing without them.</summary>
    public void Show(Painting? painting)
    {
        _painting = painting;
        _rim.Surface = painting is null || painting.Theme.IsHighContrast ? null : painting.Plain("button");
        Paint();
    }

    void Paint()
    {
        _face.Surface = _painting is { } p ? p.Pictures.Button(_unpin, _over, _kept && !_unpin, p.Theme, p.Scale) : null;
    }

    static CompositionSurfaceBrush Brush(Compositor compositor, out SpriteVisual sprite)
    {
        var brush = compositor.CreateSurfaceBrush();
        brush.Stretch = CompositionStretch.Fill;
        sprite = compositor.CreateSpriteVisual();
        sprite.Brush = brush;
        return brush;
    }
}
