using System.Numerics;
using Tack.Board.Devices;
using Tack.Board.Interop;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Look;
using Tack.Core.Pinboard.Words;
using Tack.Core.Prints;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.DirectWrite;

namespace Tack.Board.Drawing;

/// <summary>
/// Draws a print's paper and what is on it, as the XAML board's print face
/// shows it: photo paper (its colour, a fine fibre and a soft fall of light
/// from the top) holding a photo inside an even border, a linked file's
/// thumbnail whole above its name, or a note on note paper with a little
/// sharper corners. High contrast draws plain paper with an outline. The
/// shadow under the paper is a sprite of its own.
/// </summary>
static unsafe class FaceDrawer
{
    /// <summary>The paper's fibre is a 256 px square, drawn from the top left as it is.</summary>
    const float FibreSize = 256;

    static readonly Rgba Hairline = new(0, 0, 0, 0.14);
    static readonly Rgba White = new(255, 255, 255, 1);

    /// <summary>Draws <paramref name="print"/>, <paramref name="w"/> by <paramref name="h"/>, into <paramref name="painter"/>.</summary>
    /// <param name="picture">Its thumbnail, decoded at the pixels it covers; none draws the empty photo colour.</param>
    /// <param name="fibre">The paper's fibre, <paramref name="fibrePixels"/> square; none draws plain paper.</param>
    public static void Draw(Painter painter, Print print, double w, double h, FaceInk ink, Decoded? picture, ID2D1Bitmap* fibre, float fibrePixels, IDWriteFactory* write)
    {
        var sheet = new RectF(0, 0, w, h);
        var note = print.Kind == Kind.Note;
        var radius = note ? 2f : (float)BoardMetrics.PrintRadius;
        if (ink.Contrast)
        {
            painter.Fill(sheet, radius, ink.Canvas);
            painter.Outline(sheet, radius, 1, ink.CanvasText);
        }
        else
        {
            painter.Fill(sheet, radius, (note ? ink.Note.Paper : ink.Paper).At(1));
            if (fibre is not null)
            {
                painter.Picture(fibre, sheet, radius, Matrix3x2.CreateScale(FibreSize / fibrePixels));
            }
            painter.Linear(sheet, radius, Vector2.Zero, new Vector2(0, (float)h),
                (0, new Rgba(255, 255, 255, 0.5)), (0.45f, new Rgba(255, 255, 255, 0)), (1, new Rgba(60, 40, 20, 0.035)));
        }
        switch (print.Kind)
        {
            case Kind.Note when print.Note is { } body:
                NoteDrawer.Draw(painter, body, w, h, ink, write);
                break;
            case Kind.File:
                Picture(painter, print, w, h, ink, picture, whole: true);
                FileName(painter, print.Name, w, h, ink, write);
                break;
            default:
                Picture(painter, print, w, h, ink, picture, whole: false);
                break;
        }
    }

    /// <summary>The photo box's colour under its picture: white for a linked file's, shown whole.</summary>
    public static Rgba Empty(FaceInk ink, bool file) => ink.Contrast ? ink.Canvas : file ? White : ink.PhotoEmpty.At(1);

    /// <summary>The photo's box: the empty colour (white for a file), the picture over it, and a hairline where photo meets paper.</summary>
    static void Picture(Painter painter, Print print, double w, double h, FaceInk ink, Decoded? picture, bool whole)
    {
        var box = PhotoFit.Box(print.Kind, w, h);
        var radius = (float)BoardMetrics.PhotoRadius;
        painter.Fill(box, radius, Empty(ink, whole));
        if (picture is not null && print.Thumb is { } thumb)
        {
            var (dw, dh) = PhotoFit.Drawn(box, thumb, whole);
            var x = box.X + (box.W - dw) / 2;
            var y = box.Y + (box.H - dh) / 2;
            var place = Matrix3x2.CreateScale((float)(dw / picture.Width), (float)(dh / picture.Height)) * Matrix3x2.CreateTranslation((float)x, (float)y);
            var shown = whole ? new RectF(Math.Max(x, box.X), Math.Max(y, box.Y), Math.Min(dw, box.W), Math.Min(dh, box.H)) : box;
            var bitmap = painter.Bitmap(picture);
            painter.Picture(bitmap, shown, whole ? 0 : radius, place);
            Native.Release(bitmap);
        }
        painter.Outline(box, radius, ink.Contrast ? 1 : 0.5f, ink.Contrast ? ink.CanvasText : Hairline);
    }

    /// <summary>A file's name on one line under its thumbnail, cut in the middle so its start and extension both show.</summary>
    static void FileName(Painter painter, string name, double w, double h, FaceInk ink, IDWriteFactory* write)
    {
        var style = TextStyle.FileName;
        var side = BoardMetrics.PrintBorder + 2;
        var width = (float)(w - 2 * side);
        var fitted = FileNameFit.Fit(name, width > 1 ? width - 1 : 0, text => Words.Measure(write, text, style));
        using var words = Words.Lay(write, fitted, style, width, 1, wrap: false, centred: true);
        var top = h - (BoardMetrics.FileNameHeight - style.LineHeight) / 2 - style.LineHeight;
        painter.Text(words.Layout, (float)side, (float)top, ink.Contrast ? ink.CanvasText : FaceInk.Ink);
    }
}
