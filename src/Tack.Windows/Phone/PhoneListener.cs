using System.Net;
using System.Net.Sockets;
using Tack.Core.Diagnostics;
using Tack.Core.Phone.Http;
using Tack.Core.Phone.Serving;

namespace Tack.Windows.Phone;

/// <summary>
/// The phone board's listener, on this PC's NetBird address only. A
/// connection from anything NetBird does not list as a peer is closed before
/// a byte is read; WireGuard binds each peer's address to its key, so the
/// address really is that peer. At most <see cref="MaxConnections"/> are open
/// at once, and <see cref="MaxFromOne"/> from one address (more are closed at
/// once), every read and write has a timeout, and
/// each connection carries one request. A page's stream of changes stays open
/// between events, which is why the pages may hold only a few
/// (<see cref="PageStreams.Most"/>). Plain HTTP: the WireGuard tunnel
/// encrypts it end to end, and NetBird gives peers no certificates.
/// </summary>
/// <remarks>
/// Connections are served on the thread pool with async sockets, not a thread
/// each, so stalled ones cost a little memory and nothing else.
/// </remarks>
public sealed class PhoneListener : IDisposable
{
    /// <summary>Connections open at once; more are closed at once. A phone uses a few.</summary>
    public const int MaxConnections = 16;

    /// <summary>Connections open at once from one address, so one device cannot keep the others out.</summary>
    public const int MaxFromOne = 8;

    /// <summary>How long to wait after Windows fails to accept a connection, before trying again.</summary>
    static readonly TimeSpan AcceptPause = TimeSpan.FromSeconds(1);

    readonly TcpListener _listener;
    readonly Func<IPAddress, PeerMatch?> _peerAt;
    readonly PhoneHandler _handle;
    readonly string _csp;
    readonly ConnectionTimeouts _timeouts;
    readonly ConnectionPlaces _places = new(MaxConnections, MaxFromOne);
    int _stopped;

    PhoneListener(
        TcpListener listener, Func<IPAddress, PeerMatch?> peerAt, PhoneHandler handle, string csp,
        ConnectionTimeouts timeouts)
    {
        (_listener, _peerAt, _handle, _csp, _timeouts) = (listener, peerAt, handle, csp, timeouts);
        Port = ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>The port it listens on: <see cref="PhoneAddress.Port"/>, or the one picked for port 0 in tests.</summary>
    public int Port { get; }

    /// <summary>
    /// Listens on <paramref name="ip"/>:<paramref name="port"/> and answers each
    /// peer's request with <paramref name="handle"/>, sending every response with
    /// the headers all responses carry and <paramref name="csp"/> as its
    /// Content-Security-Policy. <paramref name="peerAt"/> names the peer at a
    /// connection's address, or null for one NetBird does not list (in the app,
    /// <c>PeerBook.Find</c>). Throws
    /// <see cref="PhoneServeException"/> when it cannot listen.
    /// </summary>
    public static PhoneListener Start(
        IPAddress ip, int port, Func<IPAddress, PeerMatch?> peerAt, PhoneHandler handle, string csp) =>
        Start(ip, port, peerAt, handle, csp, ConnectionTimeouts.Default);

    /// <summary>As the public <c>Start</c>, with the timeouts given: tests shorten them.</summary>
    internal static PhoneListener Start(
        IPAddress ip, int port, Func<IPAddress, PeerMatch?> peerAt, PhoneHandler handle, string csp,
        ConnectionTimeouts timeouts)
    {
        // Exclusive, so no other program can bind the same address and port beside Tack.
        var listener = new TcpListener(ip, port) { ExclusiveAddressUse = true };
        try
        {
            listener.Start();
        }
        catch (SocketException e)
        {
            listener.Stop();
            var why = e.SocketErrorCode == SocketError.AddressAlreadyInUse ? $"port {port} is in use" : e.Message;
            throw new PhoneServeException(why, e);
        }
        var serving = new PhoneListener(listener, peerAt, handle, csp, timeouts);
        _ = Task.Run(serving.AcceptAsync);
        DevTrace.Write($"phone: listening on {ip}:{serving.Port}");
        return serving;
    }

    /// <summary>Stops listening: the port closes; requests under way finish or time out.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _stopped, 1) == 0)
        {
            // Ends the accept under way, which ends the loop.
            _listener.Stop();
            DevTrace.Write($"phone: stopped listening on port {Port}");
        }
    }

    async Task AcceptAsync()
    {
        while (Volatile.Read(ref _stopped) == 0)
        {
            Socket socket;
            try
            {
                socket = await _listener.AcceptSocketAsync().ConfigureAwait(false);
            }
            catch (Exception e) when (Volatile.Read(ref _stopped) != 0 || e is ObjectDisposedException or InvalidOperationException)
            {
                return;
            }
            catch (SocketException e) when (e.SocketErrorCode is SocketError.ConnectionReset or SocketError.ConnectionAborted)
            {
                // A client that went before it was accepted.
                continue;
            }
            catch (SocketException e)
            {
                // Out of buffers or handles, say: wait a moment rather than fail again and again at once.
                DevTrace.Write($"phone: cannot accept a connection: {e.Message}");
                await Task.Delay(AcceptPause).ConfigureAwait(false);
                continue;
            }
            if (Source(socket) is not { } source || !_places.Take(source))
            {
                socket.Dispose();
                continue;
            }
            _ = Task.Run(() => ServeAsync(socket, source));
        }
    }

    /// <summary>The IPv4 address a connection comes from; null for any other.</summary>
    static IPAddress? Source(Socket socket)
    {
        try
        {
            return socket.RemoteEndPoint is IPEndPoint { Address: var address }
                && (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address) is { AddressFamily: AddressFamily.InterNetwork } v4
                ? v4
                : null;
        }
        catch (SocketException)
        {
            // It reset already.
            return null;
        }
    }

    /// <summary>One connection, start to end. Nothing it does may throw out of it.</summary>
    async Task ServeAsync(Socket socket, IPAddress source)
    {
        try
        {
            using var connection = new PhoneConnection(socket, _timeouts);
            await ServeAsync(socket, source, connection).ConfigureAwait(false);
        }
        catch (Exception e)
        {
            DevTrace.Write($"phone: a connection failed: {e.Message}");
        }
        finally
        {
            socket.Dispose();
            _places.Give(source);
        }
    }

    async Task ServeAsync(Socket socket, IPAddress source, PhoneConnection connection)
    {
        if (_peerAt(source) is not { } from)
        {
            DevTrace.Write($"phone: closed a connection from {source}, not a NetBird peer");
            return;
        }
        socket.NoDelay = true;
        var read = await connection.ReadHeadAsync().ConfigureAwait(false);
        PhoneResponse response;
        if (read.Head is { } head)
        {
            response = await _handle(head, connection, from).ConfigureAwait(false);
        }
        else if (read.Error?.Status() is { } status)
        {
            response = PhoneResponse.Empty(status);
        }
        else
        {
            return;
        }
        await connection.SendAsync(response, _csp).ConfigureAwait(false);
    }
}
