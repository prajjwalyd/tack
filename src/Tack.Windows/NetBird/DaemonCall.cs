using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;

namespace Tack.Windows.NetBird;

/// <summary>
/// One call to the NetBird service's DaemonService, which is gRPC over its pipe
/// (<see cref="DaemonPipe"/>): HTTP/2 from .NET's HttpClient, which Tack already
/// carries for updates, with the pipe as its connection, and gRPC's few bytes of
/// framing read here. The answer is read message by message as the service
/// sends it. Disposing the call ends it and closes the pipe.
/// </summary>
sealed class DaemonCall : IDisposable
{
    /// <summary>NetBird's own limit for one message from its service, which a large network's status needs.</summary>
    public const int MaxMessage = 16 << 20;

    readonly HttpClient _http;
    readonly HttpResponseMessage _response;
    readonly Stream _body;
    readonly byte[] _head = new byte[5];

    DaemonCall(HttpClient http, HttpResponseMessage response, Stream body) =>
        (_http, _response, _body) = (http, response, body);

    /// <summary>
    /// gRPC's status once the answer ended: 0 when the call succeeded, 7 when
    /// this account may not make it, 14 when the service cannot answer yet.
    /// </summary>
    public int Code => Read(_response.TrailingHeaders) ?? Read(_response.Headers) ?? Unknown;

    /// <summary>gRPC's status for an answer that never said how it ended.</summary>
    const int Unknown = 2;

    /// <summary>
    /// Calls <paramref name="method"/> with the message <paramref name="request"/>,
    /// over the pipe named <paramref name="pipe"/>. Null when no NetBird service answers.
    /// </summary>
    public static async Task<DaemonCall?> StartAsync(string pipe, string method, byte[] request, CancellationToken cancel)
    {
        // No pool of idle connections: the one connection lives as long as the
        // call, so nothing else is kept, and no timer sweeps a pool.
        var handler = new SocketsHttpHandler
        {
            PooledConnectionIdleTimeout = TimeSpan.Zero,
            ConnectCallback = (_, _) => DaemonPipe.Open(pipe) is { } open
                ? ValueTask.FromResult<Stream>(open)
                : ValueTask.FromException<Stream>(new IOException("No NetBird service answers on its pipe.")),
        };
        var http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        using var message = new HttpRequestMessage(HttpMethod.Post, $"http://netbird/daemon.DaemonService/{method}")
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionExact,
            Content = new ByteArrayContent(Framed(request)),
        };
        message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        message.Headers.TE.ParseAdd("trailers");
        try
        {
            var response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
            var body = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
            return new DaemonCall(http, response, body);
        }
        catch (HttpRequestException)
        {
            http.Dispose();
            return null;
        }
        catch
        {
            http.Dispose();
            throw;
        }
    }

    /// <summary>The next message of the answer; null once it has ended, as <see cref="Code"/> then says.</summary>
    public async Task<byte[]?> NextAsync(CancellationToken cancel)
    {
        if (_response.StatusCode != HttpStatusCode.OK)
        {
            return null;
        }
        var read = await _body.ReadAtLeastAsync(_head, _head.Length, throwOnEndOfStream: false, cancel).ConfigureAwait(false);
        if (read == 0)
        {
            return null;
        }
        var length = read == _head.Length ? BinaryPrimitives.ReadUInt32BigEndian(_head.AsSpan(1)) : uint.MaxValue;
        if (_head[0] != 0 || length > MaxMessage)
        {
            throw new InvalidDataException("NetBird's answer is not a message Tack reads.");
        }
        var message = new byte[length];
        await _body.ReadExactlyAsync(message, cancel).ConfigureAwait(false);
        return message;
    }

    public void Dispose()
    {
        _body.Dispose();
        _response.Dispose();
        _http.Dispose();
    }

    /// <summary>A message as gRPC sends it: not compressed, then its length, then the message.</summary>
    static byte[] Framed(byte[] message)
    {
        var framed = new byte[5 + message.Length];
        BinaryPrimitives.WriteUInt32BigEndian(framed.AsSpan(1), (uint)message.Length);
        message.CopyTo(framed, 5);
        return framed;
    }

    static int? Read(HttpHeaders headers) =>
        headers.TryGetValues("grpc-status", out var values) && int.TryParse(values.FirstOrDefault(), out var code) ? code : null;
}
