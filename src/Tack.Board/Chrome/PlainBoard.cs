using System.Numerics;
using Tack.Board.Theme;
using Tack.Core.Pinboard;
using Windows.UI.Composition;

namespace Tack.Board.Chrome;

/// <summary>
/// The board in high contrast: plain, in the system's window colour, outlined
/// in its text colour down the sides and along the bottom, its bottom corners
/// rounded. No felt, frame or shades.
/// </summary>
sealed class PlainBoard
{
    const float Radius = (float)BoardMetrics.BoardRadius;
    const float Height = (float)BoardMetrics.ElementHeight;

    readonly CompositionRoundedRectangleGeometry _shape;
    readonly CompositionColorBrush _fill;
    readonly CompositionColorBrush _outline;

    public PlainBoard(Compositor compositor)
    {
        Visual = compositor.CreateShapeVisual();
        _shape = compositor.CreateRoundedRectangleGeometry();
        _shape.CornerRadius = new Vector2(Radius - 0.5f);
        (_fill, _outline) = (compositor.CreateColorBrush(), compositor.CreateColorBrush());
        var sprite = compositor.CreateSpriteShape(_shape);
        // The top edge sits above the board, out of sight, so only the sides and bottom are outlined.
        (sprite.FillBrush, sprite.StrokeBrush, sprite.StrokeThickness) = (_fill, _outline, 1);
        Visual.Shapes.Add(sprite);
        Visual.IsVisible = false;
    }

    public ShapeVisual Visual { get; }

    public void Paint(BoardTheme theme, bool shown)
    {
        Visual.IsVisible = shown;
        _fill.Color = theme.Canvas.ToColor();
        _outline.Color = theme.CanvasText.ToColor();
    }

    public void Resize(double width)
    {
        var w = (float)width;
        Visual.Size = new Vector2(w, Height);
        // Inset half a pixel, so the 1 px outline falls inside the board.
        _shape.Offset = new Vector2(0.5f, -Radius);
        _shape.Size = new Vector2(w - 1, Height + Radius - 0.5f);
    }
}
