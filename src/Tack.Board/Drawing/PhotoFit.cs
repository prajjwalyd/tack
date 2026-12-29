using System.Runtime.CompilerServices;
using Tack.Core.Pinboard;
using Tack.Core.Prints;
using Tack.Core.Thumbnails;

namespace Tack.Board.Drawing;

/// <summary>
/// Where a print's picture goes on its paper: a photo fills its box inside the
/// even paper border (cropped to it); a linked file's thumbnail is shown whole
/// above its name. A picture is decoded at the pixels it covers of the painted
/// face, so it is never scaled before the screen.
/// </summary>
static class PhotoFit
{
    /// <summary>The picture's box on a print <paramref name="w"/> by <paramref name="h"/>, logical px.</summary>
    public static RectF Box(Kind kind, double w, double h)
    {
        var b = BoardMetrics.PrintBorder;
        var below = kind == Kind.File ? BoardMetrics.FileNameHeight : b;
        return new RectF(b, b, Math.Max(0, w - 2 * b), Math.Max(0, h - b - below));
    }

    /// <summary>The picture's size as drawn in <paramref name="box"/>: covering it, or whole inside it.</summary>
    public static (double W, double H) Drawn(RectF box, Thumb thumb, bool whole)
    {
        var aspect = thumb is { Width: > 0, Height: > 0 } ? thumb.Width / (double)thumb.Height : 1;
        var byWidth = ((double)box.W, box.W / aspect);
        var byHeight = (box.H * aspect, (double)box.H);
        var widthFits = byWidth.Item2 <= box.H;
        return whole == widthFits ? byWidth : byHeight;
    }

    /// <summary>The pixels a picture drawn <paramref name="drawn"/> covers at <paramref name="scale"/>.</summary>
    public static (int W, int H) Pixels((double W, double H) drawn, double scale) =>
        (Math.Max(1, (int)Math.Ceiling(drawn.W * scale)), Math.Max(1, (int)Math.Ceiling(drawn.H * scale)));

    /// <summary>The worker's key for one print's picture at one size: a new thumbnail or size is a new key.</summary>
    public static string Key(Print print, (int W, int H) pixels) =>
        $"{print.Id}/{(print.Thumb is { } thumb ? RuntimeHelpers.GetHashCode(thumb.Jpeg) : 0)}/{pixels.W}x{pixels.H}";
}
