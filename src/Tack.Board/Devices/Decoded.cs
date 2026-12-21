using Tack.Board.Interop;
using Windows.Win32.Graphics.Imaging;

namespace Tack.Board.Devices;

/// <summary>
/// A picture decoded into memory (a WIC bitmap of premultiplied BGRA), so it
/// can be made on one thread and drawn on another. Its owner releases it.
/// </summary>
sealed unsafe class Decoded : IDisposable
{
    IWICBitmap* _bitmap;

    public Decoded(IWICBitmap* bitmap)
    {
        _bitmap = bitmap;
        uint w, h;
        ((IWICBitmapSource*)bitmap)->GetSize(&w, &h);
        (Width, Height) = ((int)w, (int)h);
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>The bitmap, for Direct2D to make a bitmap of; null once released.</summary>
    public IWICBitmapSource* Source => (IWICBitmapSource*)_bitmap;

    public void Dispose() => Native.Clear(ref _bitmap);
}
