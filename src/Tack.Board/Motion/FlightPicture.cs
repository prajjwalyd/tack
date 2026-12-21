using Tack.Board.Devices;
using Tack.Core.Diagnostics;
using Windows.Win32;
using Windows.Win32.System.Com;

namespace Tack.Board.Motion;

/// <summary>A flight's picture, decoded off the UI thread at the size it first shows, as the XAML board's.</summary>
static unsafe class FlightPicture
{
    /// <summary>
    /// <paramref name="jpeg"/> decoded about <paramref name="pixelWidth"/>
    /// physical px wide (never wider than it was sent), on the thread pool;
    /// null if it cannot be. The caller owns the picture.
    /// </summary>
    public static Task<Decoded?> DecodeAsync(GraphicsDevices devices, byte[] jpeg, int pixelWidth) => Task.Run(() =>
    {
        try
        {
            // The imaging factory is free-threaded; the pool's thread joins the multithreaded apartment for it.
            _ = PInvoke.CoInitializeEx(null, COINIT.COINIT_MULTITHREADED);
            return Wic.Bytes(devices.Imaging, jpeg, Math.Max(0, pixelWidth), 0);
        }
        catch (Exception e)
        {
            DevTrace.Write($"flight: the picture could not be shown: {e.Message}");
            return null;
        }
    });
}
