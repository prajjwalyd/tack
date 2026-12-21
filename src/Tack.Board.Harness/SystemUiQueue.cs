using Tack.Board.Hosting;
using Tack.Core.Threading;
using Queue = Windows.System.DispatcherQueue;

namespace Tack.Board.Harness;

/// <summary>
/// The harness's UI thread as an <see cref="IUiQueue"/>, over the
/// Windows.System dispatcher queue the compositor already needs: no UI
/// framework, just the thread's message loop. Tack itself uses its own
/// <c>LoopQueue</c>. Made on the UI thread.
/// </summary>
sealed class SystemUiQueue : IUiQueue
{
    readonly Queue _queue = DispatcherThread.Ensure();

    public bool HasThreadAccess => _queue.HasThreadAccess;

    public bool Post(Action work) => _queue.TryEnqueue(() => work());

    public IUiTimer CreateTimer(TimeSpan delay, Action tick) => new SystemUiTimer(_queue, delay, tick);
}
