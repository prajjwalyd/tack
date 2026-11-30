using Tack.Board.Devices;
using Tack.Board.Interop;
using Tack.Core.Diagnostics;
using Windows.Foundation;
using Windows.Graphics.DirectX;
using Windows.UI.Composition;

namespace Tack.Board.Drawing;

/// <summary>
/// The board's art (the XAML board's own files under Assets) as drawing
/// surfaces, each made once and shared by every sprite that shows it: the
/// felt's wool, the frame's grain, and the pins and shadows baked at the
/// screen's scale. Pictures the worker decoded are used as they are; any
/// other is decoded here when first asked for. Lives as long as the devices.
/// UI thread only.
/// </summary>
sealed unsafe class ArtLibrary(CompositionGraphicsDevice graphics, GraphicsDevices devices, Dictionary<string, Decoded> decoded) : IDisposable
{
    /// <summary>The scales the art is baked at.</summary>
    static readonly double[] Scales = [1, 1.5, 2, 2.5];

    readonly Dictionary<string, CompositionDrawingSurface?> _surfaces = [];

    /// <summary>Where the art is: beside the exe, as the XAML board reads it.</summary>
    public static string PathOf(string file) => Path.Combine(AppContext.BaseDirectory, "Assets", file);

    /// <summary>The baked scale to draw at a screen <paramref name="scale"/>: the nearest at or above it, else the largest.</summary>
    public static double ScaleFor(double scale)
    {
        foreach (var baked in Scales)
        {
            if (baked >= scale - 0.01)
            {
                return baked;
            }
        }
        return Scales[^1];
    }

    /// <summary>A picture baked at <paramref name="artScale"/>, e.g. "rest-light" at 2 is "Board/rest-light-200.png".</summary>
    public static string Baked(string name, double artScale) => $"Board/{name}-{(int)Math.Round(artScale * 100)}.png";

    /// <summary>The paper's fibre, drawn into each print's paper rather than shown as a surface.</summary>
    public static string Fibre => "Board/fibre.png";

    /// <summary>The surface showing <paramref name="file"/> (under Assets) at its own pixels; null if it cannot be read.</summary>
    public CompositionDrawingSurface? Surface(string file)
    {
        if (_surfaces.TryGetValue(file, out var surface))
        {
            return surface;
        }
        surface = Make(file);
        _surfaces[file] = surface;
        return surface;
    }

    /// <summary>The decoded picture of <paramref name="file"/>, for drawing into another surface; null if it cannot be read.</summary>
    public Decoded? Picture(string file)
    {
        var path = PathOf(file);
        if (decoded.TryGetValue(path, out var picture))
        {
            return picture;
        }
        try
        {
            picture = Wic.File(devices.Imaging, path);
            decoded[path] = picture;
            return picture;
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or IOException)
        {
            DevTrace.Write($"board: {file} could not be read: {e.Message}");
            return null;
        }
    }

    CompositionDrawingSurface? Make(string file)
    {
        if (Picture(file) is not { } picture)
        {
            return null;
        }
        var surface = graphics.CreateDrawingSurface(new Size(picture.Width, picture.Height),
            DirectXPixelFormat.B8G8R8A8UIntNormalized, DirectXAlphaMode.Premultiplied);
        using (var painter = Painter.Begin(surface, 1))
        {
            var bitmap = painter.Bitmap(picture);
            painter.Pixels(bitmap);
            Native.Release(bitmap);
        }
        return surface;
    }

    public void Dispose()
    {
        foreach (var surface in _surfaces.Values)
        {
            surface?.Dispose();
        }
        _surfaces.Clear();
        foreach (var picture in decoded.Values)
        {
            picture.Dispose();
        }
        decoded.Clear();
    }
}
