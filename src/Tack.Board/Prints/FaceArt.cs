using Tack.Board.Devices;
using Tack.Board.Drawing;
using Tack.Board.Interop;
using Tack.Core.Pinboard.Layout;
using Tack.Core.Prints;

namespace Tack.Board.Prints;

/// <summary>A print's face drawn on the CPU, to be uploaded once: the paper, the fibre, and the photo, note or file on it.</summary>
static unsafe class FaceArt
{
    /// <summary>The face of <paramref name="print"/>, <paramref name="w"/> by <paramref name="h"/>, in a picture of <paramref name="pixels"/> at <paramref name="scale"/> pixels per logical px; the caller owns it.</summary>
    public static Decoded Draw(Print print, Painting painting, double w, double h, (int W, int H) pixels, double scale)
    {
        var devices = painting.Devices;
        var picture = Picture(print, painting, scale);
        var painter = Painter.OnCpu(devices.Imaging, devices.Factory, pixels.W, pixels.H, scale);
        try
        {
            var fibre = painting.Art.Picture(ArtLibrary.Fibre);
            var fibreBitmap = fibre is null ? null : painter.Bitmap(fibre);
            FaceDrawer.Draw(painter, print, w, h, FaceInk.Of(painting.Theme), picture, fibreBitmap, fibre?.Width ?? 0, devices.Write);
            if (fibreBitmap != null)
            {
                Native.Release(fibreBitmap);
            }
        }
        finally
        {
            painter.Dispose();
            picture?.Dispose();
        }
        return painter.Result!;
    }

    /// <summary>The print's thumbnail at the pixels it covers of the face: the worker's, or decoded now.</summary>
    static Decoded? Picture(Print print, Painting painting, double scale)
    {
        if (print.IsNote || print.Thumb is not { } thumb)
        {
            return null;
        }
        var (w, h) = PrintSize.Of(print.Kind, print.Width, print.Height);
        var box = PhotoFit.Box(print.Kind, w, h);
        var pixels = PhotoFit.Pixels(PhotoFit.Drawn(box, thumb, whole: print.IsFile), scale);
        var key = PhotoFit.Key(print, pixels);
        if (painting.Photos.Remove(key, out var decoded))
        {
            return decoded;
        }
        try
        {
            return Wic.Bytes(painting.Devices.Imaging, thumb.Jpeg, pixels.W, pixels.H);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }
}
