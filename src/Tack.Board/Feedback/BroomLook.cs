using System.Numerics;
using Tack.Board.Prints;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Input;
using Windows.UI.Composition;

namespace Tack.Board.Feedback;

/// <summary>
/// The broom in the felt's free band: a print button's disc (the baked rim and
/// soft shadow, the pale disc) with a broom drawn in 1.5 px strokes, 8 px in
/// from the frame at the board's bottom right. It sits on the board under the
/// veil, so it dims with the rest while the board folds. Faint at rest (30%),
/// clearer while the pointer is on the board (75%), and whole, brighter and its
/// broom red, under the pointer; the keyboard on it lights it as the pointer
/// does and rings it. Shown only while there are unkept prints to clear. Made
/// with the frame. UI thread only.
/// </summary>
sealed class BroomLook
{
    /// <summary>How far the baked rim reaches past the disc, px.</summary>
    const float RimMargin = 12;

    /// <summary>From the frame's inner edge to the disc, logical px.</summary>
    const double Inset = 8;

    const float Rest = 0.3f;
    const float OnBoard = 0.75f;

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

    public BroomLook(Compositor compositor, ContainerVisual board, Visual veil)
    {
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
    }

    /// <summary>Where the disc is on the board, logical px from the board's top left (the hinged layer's, 24 above the screen edge).</summary>
    public static (double X, double Y) At(double width) =>
        (width - BoardMetrics.FrameWidth - Inset - BoardHits.ButtonSize,
         BoardMetrics.ElementHeight - BoardMetrics.FrameWidth - Inset - BoardHits.ButtonSize);

    /// <summary>Its pictures, which come with the devices.</summary>
    public Visual Art => _art;

    /// <summary>Whether it shows: there are unkept prints to clear.</summary>
    public bool Shown => _shown;

    /// <summary>The board is <paramref name="width"/> wide: the broom keeps to its bottom right corner.</summary>
    public void Fit(double width)
    {
        var (x, y) = At(width);
        _visual.Offset = new Vector3((float)x, (float)y, 0);
    }

    /// <summary>Shows it while <paramref name="count"/> unkept prints are there to clear; hidden, nothing is under the pointer.</summary>
    public void Show(int count)
    {
        _shown = count > 0;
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

    /// <summary>The pointer is on the board (<paramref name="overBoard"/>) and on the broom (<paramref name="over"/>), or not.</summary>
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

    /// <summary>The keyboard is on the broom, ringed and lit as under the pointer, or not.</summary>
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
        _face.Surface = _painting is { } p ? p.Pictures.Broom(lit, p.Theme, p.Scale) : null;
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
