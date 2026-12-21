using System.Numerics;
using Tack.Board.Devices;
using Tack.Board.Drawing;
using Tack.Board.Interop;
using Tack.Board.Theme;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Layout;
using Tack.Core.Prints;
using Windows.UI.Composition;

namespace Tack.Board.Prints;

/// <summary>
/// One print's visuals, at rest: the slot placed in the row, holding the
/// card (turned by its resting tilt about the pin's centre, (50%, 7 px)) and
/// the pin over it; on the card, the rest shadow and the paper. Until the
/// devices are ready the paper is a blank card in the paper's colour; then
/// it is the print's face, drawn once into a surface of its own at the
/// screen's pixels. The XAML board's other layers (lift, buttons, badge,
/// caption, peel) belong to hover, press and motion, which come later.
/// </summary>
sealed unsafe class PrintVisual : IDisposable
{
    readonly ContainerVisual _card;
    readonly NineGridShadow _shadow;
    readonly SpriteVisual _paper;
    readonly CompositionColorBrush _blank;
    readonly CompositionSurfaceBrush _face;
    readonly PinVisual _pin;
    CompositionDrawingSurface? _surface;
    double _w;
    double _h;

    public PrintVisual(Compositor compositor)
    {
        Slot = compositor.CreateContainerVisual();
        _card = compositor.CreateContainerVisual();
        _shadow = new NineGridShadow(compositor);
        _blank = compositor.CreateColorBrush();
        _face = compositor.CreateSurfaceBrush();
        _face.Stretch = CompositionStretch.Fill;
        _paper = compositor.CreateSpriteVisual();
        _paper.Brush = _blank;
        _pin = new PinVisual(compositor);
        _card.Children.InsertAtTop(_shadow.Visual);
        _card.Children.InsertAtTop(_paper);
        Slot.Children.InsertAtTop(_card);
        Slot.Children.InsertAtTop(_pin.Visual);
    }

    /// <summary>The print's place in the row; it goes on the row's track.</summary>
    public ContainerVisual Slot { get; }

    /// <summary>Sizes it for a print <paramref name="w"/> by <paramref name="h"/>, the paper border included.</summary>
    public void Resize(double w, double h)
    {
        (_w, _h) = (w, h);
        var size = new Vector2((float)w, (float)h);
        Slot.Size = _card.Size = _paper.Size = size;
        _card.CenterPoint = new Vector3((float)(w / 2), (float)BoardMetrics.PinY, 0);
        _shadow.Resize(w, h);
        var pin = BoardMetrics.PinSize;
        _pin.Visual.Offset = new Vector3((float)((w - pin) / 2), (float)(BoardMetrics.PinY - pin / 2), 0);
    }

    /// <summary>The slot's top left in the row's track, logical px.</summary>
    public void PlaceAt(double x, double y) => Slot.Offset = new Vector3((float)x, (float)y, 0);

    /// <summary>The resting tilt, degrees.</summary>
    public void SetTilt(double degrees) => _card.RotationAngleInDegrees = (float)degrees;

    public void SetKept(bool kept) => _pin.SetKept(kept);

    /// <summary>A blank card in the paper's colour, with no shadow or pin: the board came down before its devices.</summary>
    public void Blank(Print print, BoardTheme theme)
    {
        _blank.Color = (theme.IsHighContrast ? theme.Canvas : (print.IsNote ? theme.Note.Paper : theme.Paper).At(1)).ToColor();
        _paper.Brush = _blank;
        _paper.Size = new Vector2((float)_w, (float)_h);
        _shadow.Show(null, null, 1);
        _pin.Show(PinColor.Terracotta, null);
        ReleaseSurface();
    }

    /// <summary>Draws the print's face, its rest shadow and its pin in <paramref name="color"/>.</summary>
    public void Draw(Print print, PinColor color, Painting painting)
    {
        var scale = painting.Scale;
        var pixels = (W: Math.Max(1, (int)Math.Ceiling(_w * scale)), H: Math.Max(1, (int)Math.Ceiling(_h * scale)));
        using var face = DrawFace(print, painting, pixels);
        var surface = Upload.Surface(painting.Graphics, painting.Devices, face);
        ReleaseSurface();
        _surface = surface;
        _face.Surface = surface;
        _paper.Brush = _face;
        // The surface's whole pixels, so the face is never stretched by a fraction.
        _paper.Size = new Vector2((float)(pixels.W / scale), (float)(pixels.H / scale));
        var art = painting.Theme.IsHighContrast ? null : print.IsNote ? ShadowArt.Note : ShadowArt.Rest;
        _shadow.Show(art, art is null ? null : painting.Themed(art.Name), painting.ArtScale);
        _pin.Show(color, painting);
    }

    public void Dispose()
    {
        ReleaseSurface();
        Slot.Dispose();
    }

    /// <summary>The print's face, drawn on the CPU at <paramref name="pixels"/>, to be uploaded once.</summary>
    Decoded DrawFace(Print print, Painting painting, (int W, int H) pixels)
    {
        var devices = painting.Devices;
        var picture = Picture(print, painting);
        var painter = Painter.OnCpu(devices.Imaging, devices.Factory, pixels.W, pixels.H, painting.Scale);
        try
        {
            var fibre = painting.Art.Picture(ArtLibrary.Fibre);
            var fibreBitmap = fibre is null ? null : painter.Bitmap(fibre);
            FaceDrawer.Draw(painter, print, _w, _h, FaceInk.Of(painting.Theme), picture, fibreBitmap, fibre?.Width ?? 0, devices.Write);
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

    /// <summary>The print's thumbnail at the pixels it covers: the worker's, or decoded now.</summary>
    static Decoded? Picture(Print print, Painting painting)
    {
        if (print.IsNote || print.Thumb is not { } thumb)
        {
            return null;
        }
        var box = PhotoFit.Box(print.Kind, PrintSizeOf(print).W, PrintSizeOf(print).H);
        var pixels = PhotoFit.Pixels(PhotoFit.Drawn(box, thumb, whole: print.IsFile), painting.Scale);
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

    static (double W, double H) PrintSizeOf(Print print) => PrintSize.Of(print.Kind, print.Width, print.Height);

    void ReleaseSurface()
    {
        _face.Surface = null;
        _surface?.Dispose();
        _surface = null;
    }
}
