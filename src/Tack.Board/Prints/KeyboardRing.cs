using System.Numerics;
using Tack.Board.Theme;
using Tack.Core.Pinboard.Look;
using Windows.UI.Composition;

namespace Tack.Board.Prints;

/// <summary>
/// The keyboard's focus ring: a bright 2 px ring between two dark hairlines, so
/// it reads on felt and paper in both themes; one ring in the highlight colour
/// under high contrast. It lies <c>outset</c> px outside a box (a print's card,
/// the hint card, the tip's close button) whose outer corner is <c>radius</c>,
/// on the box's own visual, so it turns and lifts with it. Made the first time
/// it shows, so a print the keyboard never visits costs nothing for it. UI
/// thread only.
/// </summary>
/// <param name="parent">The box's visual; the ring goes on top of its children.</param>
sealed class KeyboardRing(ContainerVisual parent, double outset, double radius)
{
    /// <summary>How far a print's ring lies outside its card.</summary>
    public const double CardOutset = 5;

    /// <summary>The ring's outer corner around a card.</summary>
    public const double CardRadius = 8;

    /// <summary>Each stroke's distance in from the ring's outer edge, its thickness: the outer hairline, the ring, the inner hairline.</summary>
    static readonly (float Inset, float Thickness)[] Strokes = [(0, 1), (1, 2), (3, 1)];

    ShapeVisual? _visual;
    CompositionRoundedRectangleGeometry[]? _shapes;
    CompositionSpriteShape[]? _sprites;
    (double W, double H) _size;

    /// <summary>The box is <paramref name="w"/> by <paramref name="h"/>, logical px.</summary>
    public void Fit(double w, double h)
    {
        _size = (w, h);
        if (_visual is not null)
        {
            Lay();
        }
    }

    /// <summary>Shows the ring in <paramref name="theme"/>'s colours, or hides it.</summary>
    public void Show(bool on, BoardTheme theme)
    {
        if (on && _visual is null)
        {
            Make();
        }
        if (_visual is null)
        {
            return;
        }
        Paint(theme);
        _visual.IsVisible = on;
    }

    /// <summary>The theme changed: a ring already made takes its colours.</summary>
    public void Repaint(BoardTheme theme)
    {
        if (_visual is not null)
        {
            Paint(theme);
        }
    }

    /// <summary>The ring's colour and its hairlines', which high contrast has none of.</summary>
    public static (Rgba? Edge, Rgba Ring) Colours(BoardTheme theme) => theme.IsHighContrast
        ? (null, theme.Highlight)
        : (theme.IsDark ? new Rgba(0, 0, 0, 0.72) : new Rgba(0, 20, 10, 0.66), new Rgba(255, 255, 255, 0.96));

    void Make()
    {
        var compositor = parent.Compositor;
        _visual = compositor.CreateShapeVisual();
        _visual.IsVisible = false;
        _shapes = new CompositionRoundedRectangleGeometry[Strokes.Length];
        _sprites = new CompositionSpriteShape[Strokes.Length];
        for (var i = 0; i < Strokes.Length; i++)
        {
            _shapes[i] = compositor.CreateRoundedRectangleGeometry();
            _sprites[i] = compositor.CreateSpriteShape(_shapes[i]);
            _sprites[i].StrokeThickness = Strokes[i].Thickness;
            _visual.Shapes.Add(_sprites[i]);
        }
        Lay();
        parent.Children.InsertAtTop(_visual);
    }

    /// <summary>Each stroke runs along the middle of its band, so it covers whole pixels and stays crisp.</summary>
    void Lay()
    {
        var (w, h) = ((float)(_size.W + 2 * outset), (float)(_size.H + 2 * outset));
        _visual!.Size = new Vector2(w, h);
        _visual.Offset = new Vector3((float)-outset, (float)-outset, 0);
        for (var i = 0; i < Strokes.Length; i++)
        {
            var (inset, thickness) = Strokes[i];
            var edge = inset + thickness / 2;
            _shapes![i].Offset = new Vector2(edge);
            _shapes[i].Size = new Vector2(Math.Max(0, w - 2 * edge), Math.Max(0, h - 2 * edge));
            _shapes[i].CornerRadius = new Vector2(Math.Max(0, (float)radius - edge));
        }
    }

    void Paint(BoardTheme theme)
    {
        var compositor = parent.Compositor;
        var (edge, ring) = Colours(theme);
        _sprites![0].StrokeBrush = _sprites[2].StrokeBrush = edge is { } hairlines ? compositor.CreateColorBrush(hairlines.ToColor()) : null;
        _sprites[1].StrokeBrush = compositor.CreateColorBrush(ring.ToColor());
    }
}
