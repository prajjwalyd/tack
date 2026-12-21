namespace Tack.Core.Phone.Http;

/// <summary>
/// A response body that goes on until either side ends it: Server-Sent
/// Events, sent as they come. The server's connection writes each one and
/// disposes the stream when it is done, however it ends.
/// </summary>
public interface IEventStream : IDisposable
{
    /// <summary>
    /// The next event's bytes, once there is one; null when the stream is
    /// over. Throws <see cref="OperationCanceledException"/> when
    /// <paramref name="cancel"/> is (the client went).
    /// </summary>
    Task<byte[]?> NextAsync(CancellationToken cancel);
}
