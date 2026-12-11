using Tack.Core.Diagnostics;
using Tack.Core.Phone.Http;

namespace Tack.Core.Phone.Serving;

/// <summary>
/// The phone pages listening to one server (GET /api/events): each holds a
/// stream, woken by a change to the board's prints or to its own device's
/// standing (<see cref="PageStream"/> says what each device hears). At most
/// <see cref="PerDevice"/> are open for a device and <see cref="Most"/> in
/// all. A new one past a device's own two ends its oldest, so a page that
/// comes back (its old connection perhaps dead without a word) always gets
/// in, and the one it ends is told "bye", so its page does not take the
/// place back and start a tug of war. Past the most in all, the oldest stream of a device still waiting for
/// the user's answer goes first; a device that waits never ends an allowed
/// device's stream, and is refused instead when only those are left.
/// Disposing ends them all: the server stopped. Safe on any thread.
/// </summary>
public sealed class PageStreams : IDisposable
{
    /// <summary>Streams one device may hold: a page in view, and one more in another window.</summary>
    public const int PerDevice = 2;

    /// <summary>
    /// Streams open at once. Each holds a connection, so this stays well under
    /// the listener's own limit and leaves room for the pages' other requests.
    /// </summary>
    public const int Most = 8;

    readonly Lock _lock = new();
    readonly TimeProvider _time;

    /// <summary>Oldest first.</summary>
    readonly List<PageStream> _open = [];

    bool _disposed;

    /// <param name="time">The clock a waiting device's stream is timed by.</param>
    public PageStreams(TimeProvider time) => _time = time;

    /// <summary>
    /// A stream for the device with WireGuard key <paramref name="key"/>,
    /// which asks <paramref name="listening"/> before each event. For a device
    /// waiting for the user's answer, <paramref name="waitLeft"/> is how long
    /// until its request lapses, and the stream ends then; null for an
    /// allowed device. One that opens after the server stopped has already
    /// ended. Null when a waiting device would push out an allowed one.
    /// </summary>
    public IEventStream? Open(string key, TimeSpan? waitLeft, Func<Task<Listening>> listening)
    {
        var stream = new PageStream(this, key, listening, waitLeft, _time);
        lock (_lock)
        {
            if (_disposed)
            {
                stream.End();
                return stream;
            }
            _open.Add(stream);
            if (_open.Count(s => s.Key == key) > PerDevice)
            {
                EndAt(_open.FindIndex(s => s.Key == key));
            }
            if (_open.Count > Most)
            {
                var waiting = _open.FindIndex(s => s.Waiting);
                if (waiting == _open.Count - 1)
                {
                    // Only the newcomer waits: it does not get in.
                    _open.RemoveAt(waiting);
                    stream.End();
                    return null;
                }
                EndAt(waiting < 0 ? 0 : waiting);
            }
            DevTrace.Write($"phone: a page listens for changes ({_open.Count} in all)");
        }
        return stream;
    }

    /// <summary>The board's prints changed: the allowed devices' pages look again.</summary>
    public void PrintsChanged()
    {
        lock (_lock)
        {
            foreach (var stream in _open)
            {
                stream.PrintsChanged();
            }
        }
    }

    /// <summary>
    /// The device with <paramref name="key"/> was answered, allowed or
    /// removed: its own pages look again, or their streams end.
    /// </summary>
    public void StandingChanged(string key)
    {
        lock (_lock)
        {
            foreach (var stream in _open.Where(s => s.Key == key))
            {
                stream.StandingChanged();
            }
        }
    }

    /// <summary>Ends every stream, and any opened from now on.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            foreach (var stream in _open)
            {
                stream.End();
            }
            DevTrace.Write($"phone: the {_open.Count} pages listening are let go");
            _open.Clear();
        }
    }

    /// <summary>A stream's connection is done with it.</summary>
    internal void Remove(PageStream stream)
    {
        lock (_lock)
        {
            if (_open.Remove(stream))
            {
                DevTrace.Write($"phone: a page stopped listening ({_open.Count} in all)");
            }
        }
    }

    /// <summary>Ends the stream at <paramref name="index"/> for a newer one, saying so. Under the lock.</summary>
    void EndAt(int index)
    {
        DevTrace.Write("phone: an older page listening is let go for a newer one");
        _open[index].End(farewell: true);
        _open.RemoveAt(index);
    }
}
