using System.Net.Sockets;
using Tack.Core.Diagnostics;
using Tack.Core.NetBird;
using Tack.Core.Phone;
using Tack.Core.Phone.Serving;
using Tack.Core.Threading;
using Tack.Windows.NetBird;
using Tack.Windows.Phone;

namespace Tack.Services.Phone;

/// <summary>
/// Keeps the phone server in step with the switch and NetBird: serving on this
/// PC's NetBird address while the switch is on and NetBird gives it one, and
/// stopping when NetBird goes or moves this PC to another address
/// (<see cref="ServingPlan"/>). Also says how NetBird stands, and why the
/// board could not be served. Safe on any thread.
/// </summary>
/// <remarks>
/// While the switch is on it follows NetBird (<see cref="NetBirdFollow"/>),
/// which tells it each change NetBird makes; with it off, NetBird is only
/// looked at when Settings asks. Each change is a reconcile on the thread
/// pool, one at a time: nudges during one make it run once more
/// (<see cref="OneAtATime"/>). Its lock is never held while waiting on
/// NetBird, the server or the app's own lock.
/// </remarks>
/// <param name="ui">The UI thread, where NetBird's service is watched (<see cref="NetBirdFollow"/>).</param>
/// <param name="changed">Something it shows changed. Called on the thread pool.</param>
/// <param name="stopped">A server stopped, so the requests waiting on it go. Called on the thread pool.</param>
sealed class PhoneServing(SettingsChanges settings, IUiQueue ui, Action changed, Action stopped) : IDisposable
{
    readonly Lock _lock = new();
    IPhoneHost? _host;
    OneAtATime? _reconcile;
    PhoneServer? _server;
    NetBirdFollow? _follow;

    /// <summary>What following NetBird last told; null until it has, and while the switch is off.</summary>
    NetBirdLook? _latest;

    /// <summary>Taken as connected until a look says otherwise, as Settings shows it from board.json alone.</summary>
    NetBirdState _netBird = NetBirdState.Connected;
    string? _error;
    bool _looking;
    bool _disposed;

    /// <summary>Read the first time a server starts. Reconciles only, which run one at a time.</summary>
    PhoneFiles? _files;

    /// <summary>How NetBird stands, where the board is served (null while it is not), and why it could not be.</summary>
    public (NetBirdState NetBird, string? Address, string? Error) Now
    {
        get
        {
            lock (_lock)
            {
                return (_netBird, _server?.Address, _error);
            }
        }
    }

    /// <summary>From now on the routes get <paramref name="host"/>, and nudges reconcile. Once.</summary>
    public void Start(IPhoneHost host)
    {
        _host = host;
        _reconcile = new OneAtATime("phone: reconcile", ReconcileAsync);
    }

    /// <summary>Looks at the switch again, in the background.</summary>
    public void Nudge() => _reconcile?.Nudge();

    /// <summary>The board's prints changed: the allowed devices' pages listening, if any, look again.</summary>
    public void TellPrints() => Running()?.TellPrints();

    /// <summary>The device with <paramref name="key"/> was answered, allowed or removed: its pages listening, if any, look again.</summary>
    public void TellDevice(string key) => Running()?.TellDevice(key);

    /// <summary>
    /// With the switch off, looks at NetBird in the background, so the page can
    /// say what turning it on needs; one look at a time. A change it finds is told.
    /// </summary>
    public void Look()
    {
        lock (_lock)
        {
            if (_looking || _disposed)
            {
                return;
            }
            _looking = true;
        }
        Background.Run("phone: looking at NetBird", async () =>
        {
            var found = false;
            try
            {
                var now = (await NetBirdDaemon.LookAsync().ConfigureAwait(false)).State;
                // Once the switch is on, following NetBird says how it is.
                var off = !settings.Current.Phone.On;
                lock (_lock)
                {
                    if (off && now != _netBird)
                    {
                        (_netBird, found) = (now, true);
                    }
                }
            }
            finally
            {
                lock (_lock)
                {
                    _looking = false;
                }
            }
            if (found)
            {
                changed();
            }
        });
    }

    /// <summary>Stops serving and following NetBird, for good: Tack is quitting.</summary>
    public void Dispose()
    {
        PhoneServer? server;
        NetBirdFollow? follow;
        lock (_lock)
        {
            _disposed = true;
            (server, follow, _server, _follow) = (_server, _follow, null, null);
        }
        follow?.Dispose();
        server?.Dispose();
    }

    /// <summary>Serves or stops serving to match the switch and what NetBird last told.</summary>
    Task ReconcileAsync()
    {
        var on = settings.Current.Phone.On;
        Follow(on);
        var shown = false;
        PhoneServer? gone = null, kept = null;
        NetBirdStatus? status;
        ServingPlan plan;
        lock (_lock)
        {
            // Switched on, and nothing told yet: the first look is on its way, and nudges again.
            if (_disposed || (on && _latest is null))
            {
                return Task.CompletedTask;
            }
            status = _latest?.Status;
            if (_latest is { State: var now } && now != _netBird)
            {
                (_netBird, shown) = (now, true);
            }
            plan = ServingPlan.For(_server?.Ip, status);
            if (plan.Stop)
            {
                (gone, _server, shown) = (_server, null, true);
            }
            kept = plan.Keep ? _server : null;
            if (!on && _error is not null)
            {
                (_error, shown) = (null, true);
            }
        }
        if (gone is not null)
        {
            gone.Dispose();
            stopped();
        }
        if (kept is not null)
        {
            var address = kept.Address;
            kept.Update(status!);
            shown |= kept.Address != address;
        }
        if (plan.Start)
        {
            shown |= Serve(status!);
        }
        if (shown)
        {
            changed();
        }
        return Task.CompletedTask;
    }

    /// <summary>Starts a server on <paramref name="status"/>'s address, or keeps why it could not. False if Tack is quitting.</summary>
    bool Serve(NetBirdStatus status)
    {
        PhoneServer? server = null;
        string? error = null;
        try
        {
            server = PhoneServer.Start(status, _host!, _files ??= PhonePageFiles.Read());
        }
        catch (PhoneServeException e)
        {
            DevTrace.Write($"phone: cannot serve the board: {e}");
            error = PhoneWords.StartFailed((e.InnerException as SocketException)?.SocketErrorCode);
        }
        lock (_lock)
        {
            if (!_disposed)
            {
                (_server, _error) = (server, error);
                return true;
            }
        }
        server?.Dispose();
        return false;
    }

    /// <summary>The server running now, if any.</summary>
    PhoneServer? Running()
    {
        lock (_lock)
        {
            return _server;
        }
    }

    /// <summary>Follows NetBird while the switch is on, and lets it go, forgetting what it told, when it is off.</summary>
    void Follow(bool on)
    {
        NetBirdFollow? dropped = null;
        lock (_lock)
        {
            if (on && _follow is null && !_disposed)
            {
                _follow = new NetBirdFollow(Seen, ui);
            }
            else if (!on)
            {
                (dropped, _follow, _latest) = (_follow, null, null);
            }
        }
        dropped?.Dispose();
    }

    /// <summary>Following NetBird told something new: keep it, and reconcile.</summary>
    void Seen(NetBirdLook look)
    {
        lock (_lock)
        {
            if (_follow is null)
            {
                // Told just as the switch went off.
                return;
            }
            _latest = look;
        }
        Nudge();
    }
}
