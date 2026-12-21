using Tack.Core.Threading;
using Queue = Windows.System.DispatcherQueue;

namespace Tack.Board.Hosting;

/// <summary>
/// The UI thread as an <see cref="IUiQueue"/>, over the Windows.System
/// dispatcher queue the compositor already needs: no UI framework, just the
/// thread's message loop. Made on the UI thread.
/// </summary>
public sealed class SystemUiQueue : IUiQueue
{
    readonly Queue _queue = DispatcherThread.Ensure();

    public bool HasThreadAccess => _queue.HasThreadAccess;

    public bool Post(Action work) => _queue.TryEnqueue(() => work());

    public IUiTimer CreateTimer(TimeSpan delay, Action tick) => new SystemUiTimer(_queue, delay, tick);
}
