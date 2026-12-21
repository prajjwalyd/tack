using System.Threading.Channels;
using Tack.Core.Diagnostics;

namespace Tack.Link;

/// <summary>
/// One end of a connected link, on either side: it reads the other side's
/// messages in order and writes this side's, one at a time, from a queue, so
/// any thread may send without waiting for the pipe. Reading and writing run
/// at once on the same duplex stream. The stream belongs to the caller.
/// </summary>
public sealed class LinkPeer(Stream stream)
{
    readonly Channel<LinkMessage> _out = Channel.CreateUnbounded<LinkMessage>(new UnboundedChannelOptions { SingleReader = true });
    Task _writing = Task.CompletedTask;

    /// <summary>Queues <paramref name="message"/> to be written. False once the link is closing and it will never go. Any thread.</summary>
    public bool Send(LinkMessage message) => _out.Writer.TryWrite(message);

    /// <summary>
    /// Writes what is queued and reads until the other side closes the stream,
    /// sends something that is not a message of this protocol, or
    /// <paramref name="cancel"/> fires. Each message read goes to
    /// <paramref name="received"/>, in order, on the reading task: the caller
    /// hands it to its own thread. Never throws for a broken link: it ends.
    /// </summary>
    public async Task RunAsync(Action<LinkMessage> received, CancellationToken cancel)
    {
        _writing = WriteAllAsync(cancel);
        try
        {
            while (await LinkFrames.ReadAsync(stream, cancel).ConfigureAwait(false) is { } message)
            {
                received(message);
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ObjectDisposedException or OperationCanceledException)
        {
            DevTrace.Write($"link: reading stopped: {e.GetType().Name}: {e.Message}");
        }
        finally
        {
            _out.Writer.TryComplete();
        }
        await _writing.ConfigureAwait(false);
    }

    /// <summary>
    /// Sends nothing more after what is queued; the task ends once that is
    /// written (or cannot be), so a last message can reach the other side
    /// before the stream is closed.
    /// </summary>
    public Task FinishAsync()
    {
        _out.Writer.TryComplete();
        return _writing;
    }

    async Task WriteAllAsync(CancellationToken cancel)
    {
        try
        {
            await foreach (var message in _out.Reader.ReadAllAsync(cancel).ConfigureAwait(false))
            {
                await LinkFrames.WriteAsync(stream, message, cancel).ConfigureAwait(false);
            }
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException)
        {
            // The other side is gone; reading notices too and ends the link.
            DevTrace.Write($"link: writing stopped: {e.GetType().Name}: {e.Message}");
            _out.Writer.TryComplete();
        }
    }
}
