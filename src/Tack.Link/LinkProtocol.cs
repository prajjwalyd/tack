namespace Tack.Link;

/// <summary>
/// The version of the messages. Settings says its version first
/// (<see cref="FromSettings.Hello"/>), and Tack answers a different one with
/// <see cref="FromTack.Mismatch"/> and nothing else, so a Settings from
/// another build never misreads a message. Raise it whenever a message changes
/// shape; Hello and Mismatch themselves never change.
/// </summary>
public static class LinkProtocol
{
    public const int Version = 1;

    /// <summary>
    /// The largest message either side reads, in bytes. The biggest real one,
    /// a snapshot with release notes and a long device list, is a few KB; a
    /// length beyond this means the stream is not speaking the protocol.
    /// </summary>
    public const int MaxMessageBytes = 1 << 20;
}
