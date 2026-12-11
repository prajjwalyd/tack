using System.Text;
using System.Threading.Channels;
using Tack.Core.Phone.Http;

namespace Tack.Windows.Tests.Phone;

/// <summary>A stream whose events a test sends one at a time, and which says when the connection lets it go.</summary>
sealed class FakeEvents : IEventStream
{
    readonly Channel<byte[]> _events = Channel.CreateUnbounded<byte[]>();
    readonly TaskCompletionSource _disposed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Done once the connection has disposed the stream.</summary>
    public Task Disposed => _disposed.Task;

    public void Send(string text) => _events.Writer.TryWrite(Encoding.UTF8.GetBytes(text));

    public void End() => _events.Writer.TryComplete();

    public async Task<byte[]?> NextAsync(CancellationToken cancel) =>
        await _events.Reader.WaitToReadAsync(cancel) && _events.Reader.TryRead(out var bytes) ? bytes : null;

    public void Dispose() => _disposed.TrySetResult();
}
