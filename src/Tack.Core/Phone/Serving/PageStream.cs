using System.Threading.Channels;
using Tack.Core.Phone.Http;

namespace Tack.Core.Phone.Serving;

/// <summary>
/// One page's stream of changes (<see cref="PageStreams"/>). Changes that come
/// while one is being sent make one more event, not one each. Before each
/// event the device is checked again, as a request would be; one that may no
/// longer listen ends the stream instead. Safe on any thread.
/// </summary>
internal sealed class PageStream : IEventStream
{
    readonly PageStreams _owner;
    readonly Func<Task<bool>> _mayListen;

    /// <summary>Holds at most one change: more while it waits are the same change.</summary>
    readonly Channel<bool> _changes = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    /// <param name="key">The device's WireGuard key.</param>
    /// <param name="mayListen">Whether the device may still listen, from a fresh look.</param>
    public PageStream(PageStreams owner, string key, Func<Task<bool>> mayListen)
    {
        (_owner, Key, _mayListen) = (owner, key, mayListen);
    }

    public string Key { get; }

    public async Task<byte[]?> NextAsync(CancellationToken cancel)
    {
        // Nothing to read once it has ended, even a change that came first.
        if (!await _changes.Reader.WaitToReadAsync(cancel).ConfigureAwait(false) || !_changes.Reader.TryRead(out _))
        {
            return null;
        }
        return await _mayListen().ConfigureAwait(false) ? ChangeEvent.Bytes : null;
    }

    /// <summary>Something the page shows may have changed.</summary>
    public void Wake() => _changes.Writer.TryWrite(true);

    /// <summary>Ends the stream: a change not yet sent is dropped.</summary>
    public void End()
    {
        _changes.Writer.TryComplete();
        _changes.Reader.TryRead(out _);
    }

    /// <summary>The connection is done with it.</summary>
    public void Dispose()
    {
        End();
        _owner.Remove(this);
    }
}
