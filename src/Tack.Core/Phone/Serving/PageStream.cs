using System.Threading.Channels;
using Tack.Core.Phone.Http;

namespace Tack.Core.Phone.Serving;

/// <summary>
/// One page's stream of changes (<see cref="PageStreams"/>). Changes that come
/// while one is being sent make one more event, not one each. Before each
/// event the device is checked again, as a request would be: one that may no
/// longer listen ends the stream instead, and one still waiting for the
/// user's answer is told only of a change to its own standing, never of the
/// board's prints. Safe on any thread.
/// </summary>
internal sealed class PageStream : IEventStream
{
    /// <summary>What changed since the last event, in <see cref="_pending"/>.</summary>
    const int Prints = 1, Standing = 2;

    readonly PageStreams _owner;
    readonly Func<Task<Listening>> _listening;

    /// <summary>Holds at most one wake: more while it waits are the same wake.</summary>
    readonly Channel<bool> _wakes = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    int _pending;

    /// <param name="key">The device's WireGuard key.</param>
    /// <param name="listening">Whether, and how, the device may still listen, from a fresh look.</param>
    public PageStream(PageStreams owner, string key, Func<Task<Listening>> listening)
    {
        (_owner, Key, _listening) = (owner, key, listening);
    }

    public string Key { get; }

    public async Task<byte[]?> NextAsync(CancellationToken cancel)
    {
        // Nothing to read once it has ended, even a change that came first.
        while (await _wakes.Reader.WaitToReadAsync(cancel).ConfigureAwait(false) && _wakes.Reader.TryRead(out _))
        {
            var changed = Interlocked.Exchange(ref _pending, 0);
            if (changed == 0)
            {
                // Told already, with the event before.
                continue;
            }
            switch (await _listening().ConfigureAwait(false))
            {
                case Listening.Allowed:
                case Listening.Waiting when (changed & Standing) != 0:
                    return ChangeEvent.Bytes;
                case Listening.No:
                    return null;
            }
        }
        return null;
    }

    /// <summary>The board's prints changed.</summary>
    public void PrintsChanged() => Wake(Prints);

    /// <summary>The device was answered, allowed or removed.</summary>
    public void StandingChanged() => Wake(Standing);

    /// <summary>Ends the stream: a change not yet sent is dropped.</summary>
    public void End()
    {
        _wakes.Writer.TryComplete();
        _wakes.Reader.TryRead(out _);
    }

    /// <summary>The connection is done with it.</summary>
    public void Dispose()
    {
        End();
        _owner.Remove(this);
    }

    void Wake(int what)
    {
        Interlocked.Or(ref _pending, what);
        _wakes.Writer.TryWrite(true);
    }
}
