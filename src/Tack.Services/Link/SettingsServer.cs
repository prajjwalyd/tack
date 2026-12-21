using System.IO.Pipes;
using Tack.Core.Diagnostics;
using Tack.Core.Threading;
using Tack.Link;
using Tack.Link.FromSettings;
using Tack.Link.FromTack;
using Tack.Windows.Pipes;

namespace Tack.Services.Link;

/// <summary>
/// Tack's end of the pipe to Settings. It waits for Settings to connect with
/// an overlapped wait, which costs no thread and no polling, checks that it
/// speaks this protocol, and serves one Settings at a time until it goes;
/// then it waits again. Settings connecting, everything it says and its going
/// are handed to the UI thread, in that order.
/// </summary>
public sealed class SettingsServer(IUiQueue ui) : IDisposable
{
    /// <summary>How long a client has to say <see cref="Hello"/> before it is let go.</summary>
    static readonly TimeSpan s_helloWait = TimeSpan.FromSeconds(5);

    readonly CancellationTokenSource _stop = new();
    NamedPipeServerStream? _pipe;

    /// <summary>Settings connected: its end of the link and its process. UI thread.</summary>
    public event Action<LinkPeer, int>? Connected;

    /// <summary>A message from the Settings connected. UI thread.</summary>
    public event Action<LinkMessage>? Received;

    /// <summary>The Settings connected went, however it went. UI thread.</summary>
    public event Action? Disconnected;

    /// <summary>
    /// Makes the pipe and starts waiting. False if the pipe could not be made
    /// (another Tack, or anything else, has the name): Tack runs on without
    /// Settings, and Settings says Tack is not running.
    /// </summary>
    public bool Start(string linkName)
    {
        try
        {
            _pipe = LinkPipe.Serve(linkName);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            DevTrace.Write($"link: no pipe for Settings: {e.Message}");
            return false;
        }
        _ = ServeAsync(_pipe, _stop.Token);
        return true;
    }

    async Task ServeAsync(NamedPipeServerStream pipe, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await pipe.WaitForConnectionAsync(stop).ConfigureAwait(false);
                await ServeOneAsync(pipe, stop).ConfigureAwait(false);
            }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException)
            {
                return;
            }
            catch (IOException e)
            {
                // A client that left as it came: wait for the next.
                DevTrace.Write($"link: a connection failed: {e.Message}");
            }
            Disconnect(pipe);
        }
    }

    async Task ServeOneAsync(NamedPipeServerStream pipe, CancellationToken stop)
    {
        if (await HelloAsync(pipe, stop).ConfigureAwait(false) is not { } hello)
        {
            return;
        }
        if (hello.Protocol != LinkProtocol.Version)
        {
            DevTrace.Write($"link: Settings speaks protocol {hello.Protocol}, Tack {LinkProtocol.Version}");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
            timeout.CancelAfter(s_helloWait);
            // The pipe has no buffer, so this returns once Settings has read it.
            await LinkFrames.WriteAsync(pipe, new Mismatch(LinkProtocol.Version), timeout.Token).ConfigureAwait(false);
            return;
        }
        var peer = new LinkPeer(pipe);
        ui.Post(() => Connected?.Invoke(peer, hello.ProcessId));
        await peer.RunAsync(message => ui.Post(() => Received?.Invoke(message)), stop).ConfigureAwait(false);
        ui.Post(() => Disconnected?.Invoke());
    }

    /// <summary>The client's first message, if it is a <see cref="Hello"/> that comes in time.</summary>
    static async Task<Hello?> HelloAsync(NamedPipeServerStream pipe, CancellationToken stop)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(s_helloWait);
        try
        {
            return await LinkFrames.ReadAsync(pipe, timeout.Token).ConfigureAwait(false) as Hello;
        }
        catch (InvalidDataException e)
        {
            DevTrace.Write($"link: a client that is not Settings: {e.Message}");
            return null;
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            DevTrace.Write("link: a client said nothing");
            return null;
        }
    }

    /// <summary>Lets the client go, whatever state it left the pipe in, so the next one can connect.</summary>
    static void Disconnect(NamedPipeServerStream pipe)
    {
        try
        {
            pipe.Disconnect();
        }
        catch (Exception e) when (e is InvalidOperationException or IOException or ObjectDisposedException)
        {
            DevTrace.Write($"link: disconnect: {e.Message}");
        }
    }

    /// <summary>Stops waiting and closes the pipe; a Settings still connected sees it close. UI thread.</summary>
    public void Dispose()
    {
        // The source is not disposed: the serving task may still be looking at its token.
        _stop.Cancel();
        _pipe?.Dispose();
    }
}
