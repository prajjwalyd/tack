using System.Buffers.Binary;
using System.Threading.Channels;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Logging;

namespace Tack.Windows.Tests.NetBird;

/// <summary>
/// Stands in for the NetBird service: its DaemonService's Status and
/// SubscribeStatus, gRPC over HTTP/2 on a named pipe of its own (Kestrel), so
/// the client is tested on the same wire as the real one without touching it.
/// The stream sends the current status first and then each one pushed.
/// </summary>
sealed class FakeDaemon : IAsyncDisposable
{
    readonly WebApplication _app;
    readonly Lock _lock = new();
    readonly List<Channel<byte[]>> _streams = [];
    readonly CancellationTokenSource _end = new();

    FakeDaemon(WebApplication app, string pipe) => (_app, Pipe) = (app, pipe);

    /// <summary>The pipe's name, without \\.\pipe\.</summary>
    public string Pipe { get; }

    /// <summary>The StatusResponse it answers with now, and sends first on a stream.</summary>
    public byte[] Status { get; set; } = [];

    /// <summary>A gRPC status to refuse SubscribeStatus with, as NetBird refuses an account that does not hold the connection.</summary>
    public int? Refuse { get; set; }

    /// <summary>Streams open now.</summary>
    public int Following
    {
        get
        {
            lock (_lock)
            {
                return _streams.Count;
            }
        }
    }

    public static async Task<FakeDaemon> StartAsync(string? pipe = null)
    {
        pipe ??= $"tack-test-netbird-{Guid.NewGuid():N}";
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel(kestrel => kestrel.ListenNamedPipe(pipe, listen => listen.Protocols = HttpProtocols.Http2));
        var app = builder.Build();
        var daemon = new FakeDaemon(app, pipe);
        app.Run(daemon.AnswerAsync);
        await app.StartAsync();
        return daemon;
    }

    /// <summary>Sets the status and sends it on the streams open.</summary>
    public void Push(byte[] status)
    {
        lock (_lock)
        {
            Status = status;
            foreach (var stream in _streams)
            {
                stream.Writer.TryWrite(status);
            }
        }
    }

    /// <summary>Ends the streams open, as a service stopping does.</summary>
    public async Task StopAsync()
    {
        await _end.CancelAsync();
        await _app.StopAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _end.CancelAsync();
        await _app.DisposeAsync();
        _end.Dispose();
    }

    async Task AnswerAsync(HttpContext context)
    {
        context.Response.ContentType = "application/grpc";
        if (context.Request.Path == "/daemon.DaemonService/Status")
        {
            await SendAsync(context, Status);
            context.Response.AppendTrailer("grpc-status", "0");
            return;
        }
        if (Refuse is { } code)
        {
            // Trailers only: the status comes in the headers, with nothing after them.
            context.Response.Headers["grpc-status"] = code.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return;
        }
        var pushes = Channel.CreateUnbounded<byte[]>();
        lock (_lock)
        {
            pushes.Writer.TryWrite(Status);
            _streams.Add(pushes);
        }
        try
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, _end.Token);
            await foreach (var status in pushes.Reader.ReadAllAsync(stop.Token))
            {
                await SendAsync(context, status);
            }
        }
        catch (OperationCanceledException)
        {
            context.Abort();
        }
        finally
        {
            lock (_lock)
            {
                _streams.Remove(pushes);
            }
        }
    }

    static async Task SendAsync(HttpContext context, byte[] message)
    {
        var framed = new byte[5 + message.Length];
        BinaryPrimitives.WriteUInt32BigEndian(framed.AsSpan(1), (uint)message.Length);
        message.CopyTo(framed, 5);
        await context.Response.Body.WriteAsync(framed);
        await context.Response.Body.FlushAsync();
    }
}
