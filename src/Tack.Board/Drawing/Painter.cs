using System.Numerics;
using Tack.Board.Interop;
using Tack.Core.Pinboard.Look;
using Windows.Win32;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;
using Windows.Win32.Graphics.DirectWrite;
using Windows.Win32.Graphics.Dxgi.Common;
using Windows.Win32.Graphics.Imaging;

namespace Tack.Board.Drawing;

/// <summary>
/// Draws a picture on the CPU with Direct2D, in logical px scaled to the
/// screen's pixels: a print's face, uploaded whole once drawn (see
/// <see cref="Upload"/>). Drawn on the GPU, its text and pictures left the
/// driver holding many times the memory of the face itself. Made by
/// <see cref="OnCpu"/>, finished by <see cref="Dispose"/>, which leaves the
/// picture in <see cref="Result"/>. One thread at a time.
/// </summary>
sealed unsafe class Painter : IDisposable
{
    ID2D1DeviceContext* _dc;
    IWICBitmap* _picture;

    Painter(ID2D1DeviceContext* dc, IWICBitmap* picture)
    {
        _dc = dc;
        _picture = picture;
    }

    public ID2D1DeviceContext* Context => _dc;

    /// <summary>Starts drawing a new, clear <paramref name="width"/> by <paramref name="height"/> pixel picture at <paramref name="scale"/> pixels per logical px.</summary>
    public static Painter OnCpu(IWICImagingFactory* wic, ID2D1Factory* factory, int width, int height, double scale)
    {
        IWICBitmap* bitmap;
        var format = PInvoke.GUID_WICPixelFormat32bppPBGRA;
        wic->CreateBitmap((uint)width, (uint)height, &format, WICBitmapCreateCacheOption.WICBitmapCacheOnDemand, &bitmap);
        var properties = new D2D1_RENDER_TARGET_PROPERTIES
        {
            type = D2D1_RENDER_TARGET_TYPE.D2D1_RENDER_TARGET_TYPE_SOFTWARE,
            pixelFormat = new D2D1_PIXEL_FORMAT { format = DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM, alphaMode = D2D1_ALPHA_MODE.D2D1_ALPHA_MODE_PREMULTIPLIED },
        };
        ID2D1RenderTarget* target;
        factory->CreateWicBitmapRenderTarget(bitmap, &properties, &target);
        var dc = (ID2D1DeviceContext*)Native.Query(target, ID2D1DeviceContext.IID_Guid);
        Native.Release(target);
        dc->BeginDraw();
        var transform = Matrix(Matrix3x2.CreateScale((float)scale));
        dc->SetTransform(&transform);
        dc->SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE.D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
        var clear = default(D2D1_COLOR_F);
        dc->Clear(&clear);
        return new Painter(dc, bitmap);
    }

    /// <summary>What was drawn, once disposed; the caller owns it.</summary>
    public Devices.Decoded? Result { get; private set; }

    /// <summary>A Direct2D bitmap of a decoded picture, for this painting; the caller releases it.</summary>
    public ID2D1Bitmap* Bitmap(Devices.Decoded picture)
    {
        ID2D1Bitmap* bitmap;
        _dc->CreateBitmapFromWicBitmap(picture.Source, (D2D1_BITMAP_PROPERTIES*)null, &bitmap);
        return bitmap;
    }

    /// <summary>A rounded rect filled with a colour.</summary>
    public void Fill(RectF rect, float radius, Rgba colour)
    {
        var brush = Solid(colour);
        var shape = Rounded(rect, radius);
        _dc->FillRoundedRectangle(&shape, (ID2D1Brush*)brush);
        Native.Release(brush);
    }

    /// <summary>A rounded rect's outline, <paramref name="width"/> wide, drawn inside it.</summary>
    public void Outline(RectF rect, float radius, float width, Rgba colour)
    {
        var brush = Solid(colour);
        var half = width / 2;
        var shape = Rounded(new RectF(rect.X + half, rect.Y + half, rect.W - width, rect.H - width), Math.Max(0, radius - half));
        _dc->DrawRoundedRectangle(&shape, (ID2D1Brush*)brush, width, null);
        Native.Release(brush);
    }

    public void Line(float x1, float y1, float x2, float y2, float width, Rgba colour)
    {
        var brush = Solid(colour);
        _dc->DrawLine(new D2D_POINT_2F { x = x1, y = y1 }, new D2D_POINT_2F { x = x2, y = y2 }, (ID2D1Brush*)brush, width, null);
        Native.Release(brush);
    }

    /// <summary>A rounded rect filled with a straight gradient from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public void Linear(RectF rect, float radius, Vector2 from, Vector2 to, params (float At, Rgba Colour)[] stops)
    {
        var collection = Stops(stops);
        var properties = new D2D1_LINEAR_GRADIENT_BRUSH_PROPERTIES { startPoint = Point(from), endPoint = Point(to) };
        ID2D1LinearGradientBrush* brush;
        _dc->CreateLinearGradientBrush(&properties, null, collection, &brush);
        var shape = Rounded(rect, radius);
        _dc->FillRoundedRectangle(&shape, (ID2D1Brush*)brush);
        Native.Release(brush);
        Native.Release(collection);
    }

    /// <summary>A rect filled with an elliptical gradient about <paramref name="centre"/>.</summary>
    public void Radial(RectF rect, Vector2 centre, Vector2 radius, params (float At, Rgba Colour)[] stops)
    {
        var collection = Stops(stops);
        var properties = new D2D1_RADIAL_GRADIENT_BRUSH_PROPERTIES { center = Point(centre), radiusX = radius.X, radiusY = radius.Y };
        ID2D1RadialGradientBrush* brush;
        _dc->CreateRadialGradientBrush(&properties, null, collection, &brush);
        var area = Rect(rect);
        _dc->FillRectangle(&area, (ID2D1Brush*)brush);
        Native.Release(brush);
        Native.Release(collection);
    }

    /// <summary>
    /// A rounded rect filled with <paramref name="bitmap"/>, its pixels placed
    /// by <paramref name="place"/> (from the bitmap's pixels to logical px).
    /// </summary>
    public void Picture(ID2D1Bitmap* bitmap, RectF rect, float radius, Matrix3x2 place)
    {
        var properties = new D2D1_BITMAP_BRUSH_PROPERTIES
        {
            extendModeX = D2D1_EXTEND_MODE.D2D1_EXTEND_MODE_CLAMP,
            extendModeY = D2D1_EXTEND_MODE.D2D1_EXTEND_MODE_CLAMP,
            interpolationMode = D2D1_BITMAP_INTERPOLATION_MODE.D2D1_BITMAP_INTERPOLATION_MODE_LINEAR,
        };
        ID2D1BitmapBrush* brush;
        _dc->CreateBitmapBrush(bitmap, &properties, null, &brush);
        var matrix = Matrix(place);
        brush->SetTransform(&matrix);
        var shape = Rounded(rect, radius);
        _dc->FillRoundedRectangle(&shape, (ID2D1Brush*)brush);
        Native.Release(brush);
    }

    /// <summary>Laid-out text with its top left at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public void Text(IDWriteTextLayout* layout, float x, float y, Rgba colour)
    {
        var brush = Solid(colour);
        _dc->DrawTextLayout(new D2D_POINT_2F { x = x, y = y }, layout, (ID2D1Brush*)brush, D2D1_DRAW_TEXT_OPTIONS.D2D1_DRAW_TEXT_OPTIONS_NONE);
        Native.Release(brush);
    }

    /// <summary>Laid-out text as <see cref="Text(IDWriteTextLayout*, float, float, Rgba)"/>, with the run <paramref name="strong"/> covers in its own colour.</summary>
    public void Text(IDWriteTextLayout* layout, float x, float y, Rgba colour, (uint Start, uint Length, Rgba Colour) strong)
    {
        var brush = Solid(strong.Colour);
        // A brush as the run's drawing effect: Direct2D draws those characters with it.
        layout->SetDrawingEffect((global::Windows.Win32.System.Com.IUnknown*)brush, new DWRITE_TEXT_RANGE { startPosition = strong.Start, length = strong.Length });
        Text(layout, x, y, colour);
        layout->SetDrawingEffect(null, new DWRITE_TEXT_RANGE { startPosition = strong.Start, length = strong.Length });
        Native.Release(brush);
    }

    /// <summary>A geometry's outline with round ends and joins.</summary>
    public void Stroke(ID2D1Geometry* geometry, ID2D1StrokeStyle* style, float width, Rgba colour)
    {
        var brush = Solid(colour);
        _dc->DrawGeometry(geometry, (ID2D1Brush*)brush, width, style);
        Native.Release(brush);
    }

    /// <summary>A geometry filled with a colour.</summary>
    public void FillGeometry(ID2D1Geometry* geometry, Rgba colour)
    {
        var brush = Solid(colour);
        _dc->FillGeometry(geometry, (ID2D1Brush*)brush, null);
        Native.Release(brush);
    }

    public void Dispose()
    {
        if (_dc == null)
        {
            return;
        }
        _dc->EndDraw(null, null);
        Native.Clear(ref _dc);
        Result = new Devices.Decoded(_picture);
        _picture = null;
    }

    ID2D1SolidColorBrush* Solid(Rgba colour)
    {
        var c = Colour(colour);
        ID2D1SolidColorBrush* brush;
        _dc->CreateSolidColorBrush(&c, null, &brush);
        return brush;
    }

    ID2D1GradientStopCollection* Stops((float At, Rgba Colour)[] stops)
    {
        var native = stackalloc D2D1_GRADIENT_STOP[stops.Length];
        for (var i = 0; i < stops.Length; i++)
        {
            native[i] = new D2D1_GRADIENT_STOP { position = stops[i].At, color = Colour(stops[i].Colour) };
        }
        ID2D1GradientStopCollection* collection;
        _dc->CreateGradientStopCollection(native, (uint)stops.Length, D2D1_GAMMA.D2D1_GAMMA_2_2, D2D1_EXTEND_MODE.D2D1_EXTEND_MODE_CLAMP, &collection);
        return collection;
    }

    /// <summary>A colour as Direct2D takes it: straight (not premultiplied) channels, 0 to 1.</summary>
    static D2D1_COLOR_F Colour(Rgba c) =>
        new() { r = (float)(c.Rgb.R / 255), g = (float)(c.Rgb.G / 255), b = (float)(c.Rgb.B / 255), a = (float)c.A };

    static D2D_POINT_2F Point(Vector2 v) => new() { x = v.X, y = v.Y };

    static D2D_RECT_F Rect(RectF r) => new() { left = r.X, top = r.Y, right = r.X + r.W, bottom = r.Y + r.H };

    static D2D1_ROUNDED_RECT Rounded(RectF r, float radius) => new() { rect = Rect(r), radiusX = radius, radiusY = radius };

    static D2D_MATRIX_3X2_F Matrix(Matrix3x2 m)
    {
        var result = default(D2D_MATRIX_3X2_F);
        (result.m11, result.m12, result.m21, result.m22, result.dx, result.dy) = (m.M11, m.M12, m.M21, m.M22, m.M31, m.M32);
        return result;
    }
}
