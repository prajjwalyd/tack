using System.Numerics;
using Tack.Board.Chrome;
using Tack.Board.Drawing;
using Tack.Board.Prints;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Input;
using Windows.UI.Composition;

namespace Tack.Board.Feedback;

/// <summary>
/// A round button in the felt's bottom right corner, under the veil so it
/// dims with the board while folding. Faint at rest, brighter on the board,
/// fully lit on hover or keyboard focus. UI thread only.
/// </summary>
sealed class CornerButton
{
    /// <summary>How far the baked rim reaches past the disc, px.</summary>
    const float RimMargin = 12;

    /// <summary>From the frame's inner edge to the disc, logical px.</summary>
    const double Inset = 8;

    const float Rest = 0.3f;
    const float OnBoard = 0.75f;

    readonly Icon _icon;
    readonly ChromeWidth _width;
    double _shift;
    readonly ContainerVisual _visual;
    readonly ContainerVisual _art;
    readonly CompositionSurfaceBrush _rim;
    readonly CompositionSurfaceBrush _face;
    readonly KeyboardRing _ring;
    Painting? _painting;
    bool _shown;
    bool _overBoard;
    bool _over;
    bool _focused;

    public CornerButton(Compositor compositor, ContainerVisual board, Visual veil, ChromeWidth width, Icon icon)
    {
        (_width, _icon) = (width, icon);
        var size = (float)BoardHits.ButtonSize;
        _visual = compositor.CreateContainerVisual();
        _visual.Size = new Vector2(size);
        _visual.IsVisible = false;
        _visual.Opacity = Rest;
        _art = compositor.CreateContainerVisual();
        _visual.Children.InsertAtTop(_art);
        _rim = Sprite(compositor, new Vector2(size + 2 * RimMargin), new Vector3(-RimMargin, -RimMargin, 0));
        _face = Sprite(compositor, new Vector2(size), Vector3.Zero);
        _ring = new KeyboardRing(_visual, KeyboardRing.CardOutset, size / 2 + KeyboardRing.CardOutset);
        _ring.Fit(size, size);
        // Under the veil, so it dims with the rest of the board while folding.
        board.Children.InsertBelow(_visual, veil);
        // In the corner as it is drawn, so it goes along while the board glides to a new width.
        var (x, y) = At(0);
        width.Corner(_visual, x, y);
    }

    /// <summary>Where the disc is on the board, logical px from the board's top left (the hinged layer's, 24 above the screen edge).</summary>
    public (double X, double Y) At(double width) =>
        (width - _shift - BoardMetrics.FrameWidth - Inset - BoardHits.ButtonSize,
         BoardMetrics.ElementHeight - BoardMetrics.FrameWidth - Inset - BoardHits.ButtonSize);

    /// <summary>Its pictures, which come with the devices.</summary>
    public Visual Art => _art;

    /// <summary>Whether it shows.</summary>
    public bool Shown => _shown;

    /// <summary>Leave room for the broom on the right while both buttons show.</summary>
    public void Show(bool shown, bool beside = false)
    {
        var shift = beside ? BoardHits.ButtonSize + Inset : 0;
        if (shift != _shift)
        {
            _shift = shift;
            var (x, y) = At(0);
            _width.Corner(_visual, x, y);
            _over = false;
            Paint();
        }
        _shown = shown;
        _visual.IsVisible = _shown;
        if (!_shown && _over)
        {
            _over = false;
            Paint();
        }
    }

    /// <summary>Draws it from <paramref name="painting"/>'s pictures, or nothing without them.</summary>
    public void Paint(Painting? painting)
    {
        _painting = painting;
        _rim.Surface = painting is null || painting.Theme.IsHighContrast ? null : painting.Plain("button");
        if (painting is not null)
        {
            _ring.Repaint(painting.Theme);
        }
        Paint();
    }

    /// <summary>The pointer is on the board (<paramref name="overBoard"/>) and on the button (<paramref name="over"/>), or not.</summary>
    public void Pointer(bool overBoard, bool over)
    {
        over &= _shown;
        if (overBoard == _overBoard && over == _over)
        {
            return;
        }
        (_overBoard, _over) = (overBoard, over);
        Paint();
    }

    /// <summary>The keyboard is on the button, ringed and lit as under the pointer, or not.</summary>
    public void SetFocused(bool on)
    {
        _focused = on;
        if (_painting is { } painting)
        {
            _ring.Show(on, painting.Theme);
        }
        Paint();
    }

    void Paint()
    {
        var lit = _over || _focused;
        _visual.Opacity = lit ? 1 : _overBoard ? OnBoard : Rest;
        _face.Surface = _painting is { } p ? p.Pictures.Corner(_icon, lit, p.Theme, p.Scale) : null;
    }

    CompositionSurfaceBrush Sprite(Compositor compositor, Vector2 size, Vector3 offset)
    {
        var brush = compositor.CreateSurfaceBrush();
        brush.Stretch = CompositionStretch.Fill;
        var sprite = compositor.CreateSpriteVisual();
        sprite.Brush = brush;
        sprite.Size = size;
        sprite.Offset = offset;
        _art.Children.InsertAtTop(sprite);
        return brush;
    }
}
