using System.Threading.Channels;
using Tack.Core.Phone.Http;

namespace Tack.Core.Phone.Serving;

/// <summary>
/// One page's stream of changes (<see cref="PageStreams"/>). Changes that come
/// while one is being sent make one more event, not one each. Before each
/// event the device is checked again, as a request would be: one that may no
/// longer listen ends the stream instead, and one still waiting for the
/// user's answer is told only of a change to its own standing, never of the
/// board's prints. A waiting device's stream ends when its request lapses,
/// so its page looks again and asks anew: the only timer here, and it lives
/// only while a device waits. Safe on any thread.
/// </summary>
internal sealed class PageStream : IEventStream
{
    /// <summary>What changed since the last event, in <see cref="_pending"/>.</summary>
    const int Prints = 1, Standing = 2;

    /// <summary>
    /// Past the lapse, so the gate, on its own clock, has let the request go
    /// by the time the page looks again.
    /// </summary>
    static readonly TimeSpan LapseMargin = TimeSpan.FromSeconds(1);

    readonly PageStreams _owner;
    readonly Func<Task<Listening>> _listening;

    /// <summary>Holds at most one wake: more while it waits are the same wake.</summary>
    readonly Channel<bool> _wakes = Channel.CreateBounded<bool>(
        new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    int _pending;

    /// <summary>1 while a "bye" is owed: the stream was ended for a newer one.</summary>
    int _farewell;

    /// <summary>Ends the stream when the device's wait lapses; null once it is allowed, or never waited.</summary>
    ITimer? _lapse;

    /// <param name="key">The device's WireGuard key.</param>
    /// <param name="listening">Whether, and how, the device may still listen, from a fresh look.</param>
    /// <param name="waitLeft">How long a waiting device's request has left; null for an allowed device.</param>
    public PageStream(
        PageStreams owner, string key, Func<Task<Listening>> listening, TimeSpan? waitLeft, TimeProvider time)
    {
        (_owner, Key, _listening) = (owner, key, listening);
        if (waitLeft is { } left)
        {
            _lapse = time.CreateTimer(_ => End(), null, left + LapseMargin, Timeout.InfiniteTimeSpan);
        }
    }

    public string Key { get; }

    /// <summary>Whether the device waits for the user's answer, as far as the stream last heard.</summary>
    public bool Waiting => Volatile.Read(ref _lapse) is not null;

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
                    Interlocked.Exchange(ref _lapse, null)?.Dispose();
                    return PageEvents.Change;
                case Listening.Waiting when (changed & Standing) != 0:
                    return PageEvents.Change;
                case Listening.No:
                    return null;
            }
        }
        return Interlocked.Exchange(ref _farewell, 0) == 1 ? PageEvents.Bye : null;
    }

    /// <summary>The board's prints changed.</summary>
    public void PrintsChanged() => Wake(Prints);

    /// <summary>The device was answered, allowed or removed.</summary>
    public void StandingChanged() => Wake(Standing);

    /// <summary>
    /// Ends the stream: a change not yet sent is dropped. With
    /// <paramref name="farewell"/>, a newer page took its place, and it is
    /// told so ("bye") before it ends.
    /// </summary>
    public void End(bool farewell = false)
    {
        if (farewell)
        {
            Volatile.Write(ref _farewell, 1);
        }
        Interlocked.Exchange(ref _lapse, null)?.Dispose();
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
