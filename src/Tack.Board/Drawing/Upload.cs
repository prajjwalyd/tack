using Tack.Board.Devices;
using Tack.Board.Interop;
using Windows.Foundation;
using Windows.Graphics.DirectX;
using Windows.UI.Composition;
using Windows.Win32.Graphics.Direct3D11;
using Windows.Win32.Graphics.Imaging;

namespace Tack.Board.Drawing;

/// <summary>
/// Puts a picture drawn or decoded on the CPU into a new drawing surface,
/// pixel for pixel, by writing straight into the surface's texture. Nothing
/// is drawn on the GPU: Direct2D drawing there left the driver holding many
/// times the memory of what was drawn, while the board only ever needs the
/// finished pixels.
/// </summary>
static unsafe class Upload
{
    /// <summary>A new surface the picture's size, holding <paramref name="picture"/>.</summary>
    public static CompositionDrawingSurface Surface(CompositionGraphicsDevice graphics, GraphicsDevices devices, Decoded picture)
    {
        var surface = graphics.CreateDrawingSurface(new Size(picture.Width, picture.Height),
            DirectXPixelFormat.B8G8R8A8UIntNormalized, DirectXAlphaMode.Premultiplied);
        try
        {
            Into(surface, devices, picture);
            return surface;
        }
        catch
        {
            surface.Dispose();
            throw;
        }
    }

    static void Into(CompositionDrawingSurface surface, GraphicsDevices devices, Decoded picture)
    {
        var (w, h) = (picture.Width, picture.Height);
        var stride = w * 4;
        var pixels = new byte[stride * h];
        fixed (byte* bytes = pixels)
        {
            picture.Source->CopyPixels(null, (uint)stride, (uint)pixels.Length, bytes);
            var (texture, interop, x, y) = CompositionInterop.BeginDraw(surface, ID3D11Texture2D.IID_Guid);
            ID3D11DeviceContext* context = null;
            try
            {
                devices.Direct3D->GetImmediateContext(&context);
                // The surface may be a part of a larger texture: the box is where its pixels are.
                var box = new D3D11_BOX { left = (uint)x, top = (uint)y, front = 0, right = (uint)(x + w), bottom = (uint)(y + h), back = 1 };
                context->UpdateSubresource((ID3D11Resource*)texture, 0, &box, bytes, (uint)stride, 0);
            }
            finally
            {
                Native.Clear(ref context);
                Native.Release((void*)texture);
                CompositionInterop.EndDraw(interop);
            }
        }
    }
}
