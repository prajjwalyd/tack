namespace Tack.Board.Devices;

/// <summary>
/// What the device worker hands the UI thread: the devices, and the art and
/// thumbnails it decoded for them, keyed by file and by print. The board
/// takes what it draws; whatever is left is released with the kit.
/// </summary>
sealed class DeviceKit(GraphicsDevices devices) : IDisposable
{
    public GraphicsDevices Devices { get; } = devices;

    /// <summary>Decoded art, by full path.</summary>
    public Dictionary<string, Decoded> Art { get; } = [];

    /// <summary>Decoded thumbnails, by <see cref="PhotoRequest.Key"/>.</summary>
    public Dictionary<string, Decoded> Photos { get; } = [];

    /// <summary>How long the worker took to make the devices, and then to decode, ms.</summary>
    public (double Devices, double Decode) Ms { get; set; }

    /// <summary>Releases the pictures still held; the devices go with <see cref="Dispose"/>.</summary>
    public void ReleasePictures()
    {
        foreach (var picture in Art.Values.Concat(Photos.Values))
        {
            picture.Dispose();
        }
        Art.Clear();
        Photos.Clear();
    }

    public void Dispose()
    {
        ReleasePictures();
        Devices.Dispose();
    }
}
