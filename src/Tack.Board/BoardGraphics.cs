using Tack.Board.Devices;
using Tack.Board.Drawing;
using Tack.Board.Interop;
using Tack.Board.Prints;
using Tack.Board.Theme;
using Windows.UI.Composition;

namespace Tack.Board;

/// <summary>
/// What the board draws with once its worker is done: the devices, the
/// compositor's graphics device over them, and the art. Made on the UI thread
/// from the worker's kit; released whole, with the frame or on its own when
/// a device is lost. UI thread only.
/// </summary>
sealed unsafe class BoardGraphics : IDisposable
{
    readonly DeviceKit _kit;
    readonly CompositionGraphicsDevice _graphics;

    public BoardGraphics(Compositor compositor, DeviceKit kit)
    {
        _kit = kit;
        _graphics = CompositionInterop.CreateGraphicsDevice(compositor, kit.Devices.Direct2D);
        // The library owns the decoded art from here on.
        Art = new ArtLibrary(_graphics, kit.Devices, new Dictionary<string, Decoded>(kit.Art));
        kit.Art.Clear();
        Pictures = new SmallPictures(_graphics, kit.Devices);
    }

    public ArtLibrary Art { get; }

    /// <summary>The buttons, the check, captions and the drop label.</summary>
    public SmallPictures Pictures { get; }

    /// <summary>Whether the GPU device was removed or reset since: the board must be made again.</summary>
    public bool Lost => _kit.Devices.Lost;

    /// <summary>What drawing prints takes now, in <paramref name="theme"/> at <paramref name="scale"/>.</summary>
    public Painting Painting(BoardTheme theme, double scale) => new(_graphics, Art, Pictures, _kit.Devices, _kit.Photos, theme, scale);

    /// <summary>
    /// After drawing: the worker's thumbnails not drawn (prints that left
    /// meanwhile) are released, and the devices hand back their scratch memory.
    /// </summary>
    public void Settle()
    {
        _kit.Devices.Trim();
        foreach (var picture in _kit.Photos.Values)
        {
            picture.Dispose();
        }
        _kit.Photos.Clear();
    }

    public void Dispose()
    {
        Pictures.Dispose();
        Art.Dispose();
        _graphics.Dispose();
        _kit.Dispose();
    }
}
