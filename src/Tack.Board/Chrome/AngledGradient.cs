using System.Numerics;
using Windows.UI.Composition;

namespace Tack.Board.Chrome;

/// <summary>
/// A straight gradient at an angle across a box, as the XAML board's angled
/// gradient: 0 degrees runs up, 90 to the right, and the line is just long
/// enough for the box's corners to meet the first and last stops, so the
/// bands keep their angle on any box. In the box's own px.
/// </summary>
static class AngledGradient
{
    /// <summary>A gradient at <paramref name="degrees"/> across a <paramref name="w"/> by <paramref name="h"/> box.</summary>
    public static CompositionLinearGradientBrush Make(Compositor compositor, double degrees, double w, double h)
    {
        var brush = compositor.CreateLinearGradientBrush();
        brush.MappingMode = CompositionMappingMode.Absolute;
        Aim(brush, degrees, w, h);
        return brush;
    }

    /// <summary>Lays <paramref name="brush"/> across a box of a new size.</summary>
    public static void Aim(CompositionLinearGradientBrush brush, double degrees, double w, double h)
    {
        var angle = degrees * Math.PI / 180;
        var (dx, dy) = (Math.Sin(angle), -Math.Cos(angle));
        var half = (Math.Abs(w * dx) + Math.Abs(h * dy)) / 2;
        brush.StartPoint = new Vector2((float)(w / 2 - dx * half), (float)(h / 2 - dy * half));
        brush.EndPoint = new Vector2((float)(w / 2 + dx * half), (float)(h / 2 + dy * half));
    }
}
