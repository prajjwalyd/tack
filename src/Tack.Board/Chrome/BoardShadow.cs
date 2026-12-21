using System.Numerics;
using Tack.Board.Theme;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Look;
using Windows.UI;
using Windows.UI.Composition;

namespace Tack.Board.Chrome;

/// <summary>
/// What the board casts and its outline, under it: a wide soft shadow below
/// (14 px down, 34 px blur, drawn in 6 px from the board's sides), a tight one
/// just under its edge (1 px down, 2 px blur), and a 1 px dark ring round it.
/// The wide one is a blurred rectangle, which is the product of a blurred
/// edge across and a blurred edge down: a colour fading down, as wide as the
/// board less its blurred sides, and at each side the same colour under a
/// mask fading across, so only the middle follows the board's width. The
/// tight one and the ring follow the rounded corners. All of it reaches up
/// past the board's top, out of sight above the screen.
/// </summary>
sealed class BoardShadow
{
    const double Height = BoardMetrics.ElementHeight;
    const double Radius = BoardMetrics.BoardRadius;

    /// <summary>How far up past the board's top the outline runs, so its top corners never show.</summary>
    const float Above = 40;

    const double WideSigma = 34 / 2.0;
    const double WideDrop = 14;
    const double WideInset = 6;
    const double Reach = 3 * WideSigma;

    /// <summary>The tight shadow's strength in the one pixel it shows beyond the ring.</summary>
    const double TightShare = 0.31;

    /// <summary>The wide one, down: to its blurred bottom edge, past the board's by the drop less the inset, and that edge's blur.</summary>
    const double WideHeight = Height + WideDrop - WideInset + Reach;

    /// <summary>Each blurred side of the wide one, across: its edge in the middle, 6 px in from the board's.</summary>
    const double Side = 2 * Reach;

    readonly CompositionLinearGradientBrush _fall;
    readonly CompositionColorBrush _tight;
    readonly CompositionColorBrush _ring;

    public BoardShadow(Compositor compositor, ChromeWidth width)
    {
        Visual = compositor.CreateContainerVisual();
        _fall = Gradients.Down(compositor);
        var left = Wide(compositor, Edge(compositor, Gradients.Across(compositor)), Side);
        left.Offset = new Vector3((float)(WideInset - Reach), 0, 0);
        var middle = Wide(compositor, _fall, 0);
        middle.Offset = new Vector3((float)(WideInset + Reach), 0, 0);
        width.Size(middle, -2 * (WideInset + Reach), WideHeight);
        var right = Wide(compositor, Edge(compositor, Gradients.Linear(compositor, Vector2.UnitX, Vector2.Zero)), Side);
        width.Right(right, -(WideInset + Reach), 0);

        var outline = compositor.CreateShapeVisual();
        outline.Offset = new Vector3(-4, -Above, 0);
        width.Size(outline, 8, Height + Above + 4);
        (_tight, _ring) = (compositor.CreateColorBrush(), compositor.CreateColorBrush());
        // The tight shadow, 1 px wider all round and 1 px down: beyond the ring it shows only below.
        var tightShape = compositor.CreateRoundedRectangleGeometry();
        tightShape.CornerRadius = new Vector2((float)Radius + 1);
        tightShape.Offset = new Vector2(4 - 1, Above / 2 + 1);
        width.Size(tightShape, 2, Height + Above / 2 + 1);
        var tight = compositor.CreateSpriteShape(tightShape);
        tight.FillBrush = _tight;
        // The ring: a 1 px stroke along the middle of the pixel outside the board.
        var ringShape = compositor.CreateRoundedRectangleGeometry();
        ringShape.CornerRadius = new Vector2((float)Radius + 0.5f);
        ringShape.Offset = new Vector2(4 - 0.5f, Above / 2);
        width.Size(ringShape, 1, Height + Above / 2 + 0.5f);
        var ring = compositor.CreateSpriteShape(ringShape);
        (ring.StrokeBrush, ring.StrokeThickness) = (_ring, 1);
        outline.Shapes.Add(tight);
        outline.Shapes.Add(ring);
        Visual.Children.InsertAtTop(outline);
    }

    public ContainerVisual Visual { get; }

    public void Paint(bool dark)
    {
        var tight = dark ? new Rgba(0, 0, 0, 0.5) : new Rgba(10, 20, 16, 0.25);
        var wide = dark ? new Rgba(0, 0, 0, 0.55) : new Rgba(10, 24, 18, 0.30);
        _tight.Color = tight.Times(TightShare).ToColor();
        _ring.Color = (dark ? new Rgba(0, 0, 0, 0.65) : new Rgba(20, 28, 34, 0.38)).ToColor();
        // Down the sprite: full strength until the blurred bottom edge, 14 px below the board's, less the inset.
        var bottom = Height + WideDrop - WideInset;
        Gradients.SetStops(_fall, Gradients.Profile(wide.ToColor(), [0, .. Gradients.Steps(bottom - Reach, WideHeight, 13)], WideHeight,
            y => Blur.Cover(bottom - y, WideSigma)));
    }

    /// <summary>
    /// A part of the wide one, <paramref name="across"/> wide (or bound to the
    /// board's width), painted with <paramref name="brush"/>. Its edges are
    /// hard, so the parts meet without a seam at any width.
    /// </summary>
    SpriteVisual Wide(Compositor compositor, CompositionBrush brush, double across)
    {
        var sprite = compositor.CreateSpriteVisual();
        sprite.Brush = brush;
        sprite.BorderMode = CompositionBorderMode.Hard;
        sprite.Size = new Vector2((float)across, (float)WideHeight);
        Visual.Children.InsertAtTop(sprite);
        return sprite;
    }

    /// <summary>The wide one's colour under a mask along <paramref name="across"/>: its blurred edge, from nothing to the whole.</summary>
    CompositionMaskBrush Edge(Compositor compositor, CompositionLinearGradientBrush across)
    {
        Gradients.SetStops(across, Gradients.Profile(Color.FromArgb(255, 255, 255, 255), Gradients.Steps(0, Side, 13), Side,
            x => Blur.Cover(x - Reach, WideSigma)));
        var mask = compositor.CreateMaskBrush();
        (mask.Source, mask.Mask) = (_fall, across);
        return mask;
    }
}
