using Microsoft.UI.Dispatching;
using Tack.Core.Threading;

namespace Tack.App;

/// <summary>
/// The UI thread as the services see it (<see cref="IUiQueue"/>), over WinUI's
/// <see cref="DispatcherQueue"/>, since WinUI runs that thread's message loop.
/// </summary>
sealed class DispatcherUiQueue(DispatcherQueue queue) : IUiQueue
{
    public bool HasThreadAccess => queue.HasThreadAccess;

    public bool Post(Action work) => queue.TryEnqueue(() => work());

    public IUiTimer CreateTimer(TimeSpan delay, Action tick) => new DispatcherUiTimer(queue, delay, tick);
}
