using System.Net;
using Tack.Core.Diagnostics;
using Tack.Core.NetBird;
using Tack.Core.Phone.Serving;
using Tack.Windows.Phone;

namespace Tack.Services.Phone;

/// <summary>
/// The phone board being served: the listener on this PC's NetBird address,
/// with its own peer book, pin limits and pages listening, so a server
/// started again begins afresh. Disposing it closes the port and ends the
/// pages' streams.
/// </summary>
sealed class PhoneServer : IDisposable
{
    readonly PeerBook _peers;
    readonly PageStreams _streams;
    readonly PhoneListener _listener;

    PhoneServer(PeerBook peers, PageStreams streams, PhoneListener listener) =>
        (_peers, _streams, _listener) = (peers, streams, listener);

    /// <summary>The NetBird address it listens on.</summary>
    public IPAddress Ip => _peers.Status.Ip;

    /// <summary>What a phone opens: "http://my-pc.netbird.cloud:7717", with NetBird's latest name for this PC.</summary>
    public string Address => PhoneAddress.Of(_peers.Status);

    /// <summary>
    /// Serves the board on <paramref name="status"/>'s address, on
    /// <see cref="PhoneAddress.Port"/>. Throws <see cref="PhoneServeException"/>
    /// when it cannot listen there.
    /// </summary>
    public static PhoneServer Start(NetBirdStatus status, IPhoneHost host, PhoneFiles files)
    {
        var peers = new PeerBook(status);
        var streams = new PageStreams(TimeProvider.System);
        var routes = new PhoneRoutes(host, files, peers, new PinLimits(TimeProvider.System), streams);
        var listener = PhoneListener.Start(status.Ip, PhoneAddress.Port, peers.Find, routes.HandleAsync, PhoneRoutes.Csp);
        var server = new PhoneServer(peers, streams, listener);
        DevTrace.Write($"phone: serving {server.Address}");
        return server;
    }

    /// <summary>NetBird's latest status at this address, for the peers the routes ask about and this PC's name.</summary>
    public void Update(NetBirdStatus status) => _peers.Update(status);

    /// <summary>The board's prints changed: the allowed devices' pages look again.</summary>
    public void TellPrints() => _streams.PrintsChanged();

    /// <summary>The device with <paramref name="key"/> was answered, allowed or removed: its pages look again.</summary>
    public void TellDevice(string key) => _streams.StandingChanged(key);

    public void Dispose()
    {
        _listener.Dispose();
        _streams.Dispose();
        DevTrace.Write($"phone: stopped serving {Address}");
    }
}
