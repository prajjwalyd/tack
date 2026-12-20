using System.Net.NetworkInformation;
using Tack.Core.Diagnostics;
using Tack.Core.NetBird;
using Tack.Core.Phone;
using Tack.Core.Threading;

namespace Tack.Windows.NetBird;

/// <summary>
/// Follows NetBird on this PC until disposed. The service streams its status
/// (SubscribeStatus): a first look at once, then another at each change, each
/// told as it comes, and nothing in between. When the stream ends (the service
/// stopped, or another Windows account holds the connection), what that means
/// is told, and Tack asks again only when the service starts or stops (heard
/// on the UI thread: <see cref="ServiceWatch"/>) or this PC's addresses change,
/// as Windows tells it. Nothing polls.
/// </summary>
/// <remarks>
/// A service that has just started can take a moment to open its pipe, so
/// then, and only then, Tack tries again a few times, a little later each time.
/// </remarks>
public sealed class NetBirdFollow : IDisposable
{
    /// <summary>How long after a start the service is given to open its pipe, try by try.</summary>
    static readonly int[] s_settleMs = [250, 500, 1000, 2000, 4000];

    readonly Action<NetBirdLook> _seen;
    readonly string _pipe;
    readonly CancellationTokenSource _stop = new();
    readonly SemaphoreSlim _wake = new(0);
    readonly ServiceWatch? _watch;

    /// <summary>The last look told, so one that says the same again is not.</summary>
    NetBirdLook? _told;

    /// <param name="seen">Told each new look, in order, on the thread pool. It must not throw.</param>
    /// <param name="loop">The UI thread, which waits alertably: the service's starts and stops are heard there.</param>
    public NetBirdFollow(Action<NetBirdLook> seen, IUiQueue loop) : this(seen, DaemonPipe.Name, NetBirdService.Name, loop)
    {
    }

    /// <param name="loop">Where the service is watched; none, and only an address change or <see cref="Wake"/> asks again.</param>
    internal NetBirdFollow(Action<NetBirdLook> seen, string pipe, string service, IUiQueue? loop)
    {
        (_seen, _pipe) = (seen, pipe);
        _watch = loop is null ? null : ServiceWatch.Start(service, loop, Wake);
        _ = Task.Run(() => RunAsync(service));
    }

    public void Dispose()
    {
        _stop.Cancel();
        _watch?.Dispose();
    }

    async Task RunAsync(string name)
    {
        var settle = 0;
        try
        {
            if (_watch is not null)
            {
                // A start or stop after this is heard, so the first look misses none.
                await _watch.Ready.WaitAsync(_stop.Token).ConfigureAwait(false);
            }
#if DEBUG
            if (DevNetBird.File is { } file)
            {
                Tell(await DevNetBird.LookAsync(file).ConfigureAwait(false));
                await Task.Delay(Timeout.Infinite, _stop.Token).ConfigureAwait(false);
            }
#endif
            while (true)
            {
                var ended = await FollowAsync(name).ConfigureAwait(false);
                Tell(ended);
                if (ended.State == NetBirdState.NotRunning && NetBirdService.IsRunning(name) && settle < s_settleMs.Length)
                {
                    await Task.Delay(s_settleMs[settle++], _stop.Token).ConfigureAwait(false);
                    continue;
                }
                settle = 0;
                await WaitAsync().ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception e)
        {
            DevTrace.Write($"netbird: following stopped: {e}");
        }
    }

    /// <summary>Follows the service's stream to its end, telling each look; then what the end means.</summary>
    async Task<NetBirdLook> FollowAsync(string service)
    {
        try
        {
            using var call = await DaemonCall.StartAsync(_pipe, "SubscribeStatus", NetBirdDaemon.FullStatus, _stop.Token)
                .ConfigureAwait(false);
            if (call is null)
            {
                return NetBirdDaemon.Unanswered(service);
            }
            while (await call.NextAsync(_stop.Token).ConfigureAwait(false) is { } message)
            {
                Tell(NetBirdLook.Of(DaemonStatus.Read(message)));
            }
            if (call.Code == NetBirdDaemon.PermissionDenied)
            {
                // Only the account holding the connection may follow it; one look says whose it is.
                return await NetBirdDaemon.LookAsync(_pipe, service).ConfigureAwait(false);
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or HttpRequestException)
        {
            DevTrace.Write($"netbird: the status stream ended: {e.Message}");
        }
        return NetBirdDaemon.Unanswered(service);
    }

    /// <summary>Until the service starts or stops, or an address changes: the moments NetBird may have become reachable.</summary>
    async Task WaitAsync()
    {
        NetworkChange.NetworkAddressChanged += OnAddressChanged;
        try
        {
            await _wake.WaitAsync(_stop.Token).ConfigureAwait(false);
            // Several words while it waited need one more try, not several.
            while (_wake.CurrentCount > 0)
            {
                await _wake.WaitAsync(_stop.Token).ConfigureAwait(false);
            }
        }
        finally
        {
            NetworkChange.NetworkAddressChanged -= OnAddressChanged;
        }
    }

    /// <summary>
    /// Tells a look unless it says what the last did: NetBird sends its status
    /// again for changes Tack does not read, as a peer's connection coming and going.
    /// </summary>
    void Tell(NetBirdLook look)
    {
        if (!look.Same(_told) && !_stop.IsCancellationRequested)
        {
            _told = look;
            _seen(look);
        }
    }

    void OnAddressChanged(object? sender, EventArgs e) => Wake();

    /// <summary>Asks again once it waits: the service changed, or an address did.</summary>
    internal void Wake() => _wake.Release();
}
