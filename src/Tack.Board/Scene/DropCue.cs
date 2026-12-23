using System.Numerics;
using Tack.Board.Chrome;
using Tack.Board.Prints;
using Tack.Board.Theme;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Look;
using Tack.Core.Pinboard.Motion;
using Windows.UI;
using Windows.UI.Composition;

namespace Tack.Board.Scene;

/// <summary>
/// "Here": while something pinnable is carried over the board, a soft wash of
/// light over the felt, a bright rim and a faint inner glow, the "Drop to pin"
/// label in the middle (<see cref="DropLabel"/>), and the prints a step back at
/// 0.8. Within the frame, under the veil, turning with the board. Under high
/// contrast, a dashed highlight outline and a plain label. Made only once a
/// drag comes. UI thread only.
/// </summary>
sealed class DropCue
{
    const double FadeMs = 160;
    const double LabelMs = 200;
    const double PrintsDimmed = 0.8;
    const double LabelY = 3;
    const double LabelScale = 0.97;
    const double Inset = BoardMetrics.FrameWidth;
    const double Height = BoardMetrics.BoardHeight - BoardMetrics.FrameWidth;
    const double Glow = 22;
    const double Radius = BoardMetrics.BoardRadius - Inset;
    const float Rim = 1.5f;

    readonly BoardScene _scene;
    readonly MotionKit _kit;
    readonly Compositor _compositor;
    readonly RoundedClip _clip;
    readonly CompositionRadialGradientBrush _wash;
    readonly SpriteVisual[] _glows = new SpriteVisual[4];
    readonly CompositionSpriteShape _rim;
    readonly CompositionSpriteShape _dashes;
    readonly CompositionRoundedRectangleGeometry _rimShape;

    /// <summary>The rim's top edge, straight between square corners: the rounded rim's own top is out of sight above the clip.</summary>
    readonly SpriteVisual _rimTop;
    readonly CompositionRoundedRectangleGeometry _dashShape;
    readonly ShapeVisual _lines;
    readonly SpriteVisual _washSprite;
    readonly DropLabel _label;

    public DropCue(BoardScene scene, MotionKit kit)
    {
        (_scene, _kit) = (scene, kit);
        _compositor = scene.Board.Compositor;
        Area = _compositor.CreateContainerVisual();
        Area.Offset = new Vector3((float)Inset, (float)BoardMetrics.TopHidden, 0);
        Area.IsVisible = false;
        Area.Opacity = 0;
        _clip = new RoundedClip(_compositor, Radius);
        Area.Clip = _clip.Clip;
        _wash = _compositor.CreateRadialGradientBrush();
        _wash.EllipseCenter = new Vector2(0.5f, 0.35f);
        _wash.EllipseRadius = new Vector2(0.9f, 1.2f);
        _washSprite = _compositor.CreateSpriteVisual();
        _washSprite.Brush = _wash;
        Area.Children.InsertAtTop(_washSprite);
        for (var i = 0; i < _glows.Length; i++)
        {
            _glows[i] = _compositor.CreateSpriteVisual();
            Area.Children.InsertAtTop(_glows[i]);
        }
        _lines = _compositor.CreateShapeVisual();
        (_rim, _rimShape) = Line(Rim);
        (_dashes, _dashShape) = Line(2);
        _dashes.StrokeDashArray.Add(3);
        _dashes.StrokeDashArray.Add(2);
        Area.Children.InsertAtTop(_lines);
        _rimTop = _compositor.CreateSpriteVisual();
        Area.Children.InsertAtTop(_rimTop);
        _label = new DropLabel(_compositor, _kit.Keyframer);
        Area.Children.InsertAtTop(_label.Visual);
        scene.Board.Children.InsertBelow(Area, scene.Veil);
        Settle();
    }

    /// <summary>The cue's area, the felt inside the frame.</summary>
    public ContainerVisual Area { get; }

    /// <summary>It is up, or on its way up.</summary>
    public bool Shown { get; private set; }

    /// <summary>
    /// Shows the cue, or takes it away, easing either way, for a board
    /// <paramref name="width"/> wide in <paramref name="theme"/>; the label is
    /// drawn with <paramref name="painting"/> once the devices are ready.
    /// </summary>
    public void Show(bool on, double width, BoardTheme theme, Painting? painting)
    {
        if (Shown == on)
        {
            return;
        }
        Shown = on;
        var keyframer = _kit.Keyframer;
        var fade = _kit.Clock.Scaled(FadeMs);
        if (on)
        {
            Fit(width);
            Paint(theme, painting);
            Area.IsVisible = true;
        }
        keyframer.Transition(Area, Channel.Opacity, on ? 1 : 0, fade, CubicBezier.Ease, done: () =>
        {
            if (!Shown)
            {
                Area.IsVisible = false;
            }
        });
        keyframer.Transition(_scene.Track, Channel.Opacity, on ? PrintsDimmed : 1, fade, CubicBezier.Ease);
        if (!_kit.Reduced)
        {
            var label = _kit.Clock.Scaled(LabelMs);
            keyframer.Transition(_label.Visual, Channel.Y, on ? 0 : LabelY, label, CubicBezier.QuickOut);
            keyframer.Transition(_label.Visual, Channel.Scale, on ? 1 : LabelScale, label, CubicBezier.QuickOut);
        }
    }

    /// <summary>Draws the label of a cue that is up: the drag may have come before the devices were ready.</summary>
    public void PaintLabel(Painting? painting)
    {
        if (Shown)
        {
            _label.Paint(painting);
        }
    }

    /// <summary>Puts everything where it rests while no drag is over the board (after the motions are cancelled).</summary>
    public void Settle()
    {
        Shown = false;
        Area.IsVisible = false;
        var keyframer = _kit.Keyframer;
        keyframer.Set(Area, Channel.Opacity, 0);
        keyframer.Set(_scene.Track, Channel.Opacity, 1);
        keyframer.Set(_label.Visual, Channel.Y, _kit.Reduced ? 0 : LabelY);
        keyframer.Set(_label.Visual, Channel.Scale, _kit.Reduced ? 1 : LabelScale);
    }

    /// <summary>Spans the felt inside the frame of a board <paramref name="width"/> wide.</summary>
    void Fit(double width)
    {
        var size = new Vector2((float)Math.Max(0, width - 2 * Inset), (float)Height);
        Area.Size = _washSprite.Size = _lines.Size = size;
        _clip.Resize(size.X, size.Y);
        // The rim's corners round only at the foot, and the dashes keep square corners inside the clip.
        Outline(_rimShape, size, 0.75f, (float)Radius - 0.75f, above: (float)Radius);
        Outline(_dashShape, size, 5, 0, above: 0);
        _rimTop.Offset = new Vector3(Rim, 0, 0);
        _rimTop.Size = new Vector2(Math.Max(0, size.X - 2 * Rim), Rim);
        var glow = (float)Glow;
        var sides = new (Vector2 Offset, Vector2 Size)[]
        {
            (Vector2.Zero, new(glow, size.Y)),
            (Vector2.Zero, new(size.X, glow)),
            (new(size.X - glow, 0), new(glow, size.Y)),
            (new(0, size.Y - glow), new(size.X, glow)),
        };
        for (var i = 0; i < _glows.Length; i++)
        {
            _glows[i].Offset = new Vector3(sides[i].Offset, 0);
            _glows[i].Size = sides[i].Size;
        }
        _label.Centre(size);
    }

    void Paint(BoardTheme theme, Painting? painting)
    {
        var contrast = theme.IsHighContrast;
        var wash = theme.IsDark ? new Rgba(255, 255, 255, 0.09) : new Rgba(255, 255, 255, 0.16);
        Gradients.SetStops(_wash, [(0, wash.ToColor()), (0.85, wash.Faded.ToColor())]);
        _washSprite.IsVisible = !contrast;
        _rim.StrokeBrush = _rimTop.Brush = _compositor.CreateColorBrush((theme.IsDark ? new Rgba(225, 255, 238, 0.36) : new Rgba(255, 255, 255, 0.62)).ToColor());
        _rim.StrokeThickness = contrast ? 0 : Rim;
        _rimTop.IsVisible = !contrast;
        _dashes.StrokeBrush = _compositor.CreateColorBrush(theme.Highlight.ToColor());
        _dashes.StrokeThickness = contrast ? 2 : 0;
        // The inner glow: a 22 px blur of the wash inside each edge, half the wash at the edge, a sixth at 11 px, none at 22.
        var outward = new[] { (Vector2.UnitX, Vector2.Zero), (Vector2.UnitY, Vector2.Zero), (Vector2.Zero, Vector2.UnitX), (Vector2.Zero, Vector2.UnitY) };
        for (var i = 0; i < _glows.Length; i++)
        {
            var (to, from) = outward[i];
            var gradient = Gradients.Linear(_compositor, from, to);
            Gradients.SetStops(gradient, [(0, wash.Times(0.5).ToColor()), (0.5, wash.Times(0.16).ToColor()), (1, wash.Faded.ToColor())]);
            _glows[i].Brush = gradient;
            _glows[i].IsVisible = !contrast;
        }
        _label.Paint(painting);
    }

    (CompositionSpriteShape Shape, CompositionRoundedRectangleGeometry Geometry) Line(double thickness)
    {
        var geometry = _compositor.CreateRoundedRectangleGeometry();
        var shape = _compositor.CreateSpriteShape(geometry);
        shape.StrokeThickness = (float)thickness;
        _lines.Shapes.Add(shape);
        return (shape, geometry);
    }

    /// <summary>A line <paramref name="inset"/> in from the area's edges, reaching <paramref name="above"/> past its top, out of sight.</summary>
    static void Outline(CompositionRoundedRectangleGeometry shape, Vector2 size, float inset, float radius, float above)
    {
        shape.Offset = new Vector2(inset, inset - above);
        shape.Size = new Vector2(Math.Max(0, size.X - 2 * inset), Math.Max(0, size.Y - 2 * inset + above));
        shape.CornerRadius = new Vector2(Math.Max(0, radius));
    }
}
