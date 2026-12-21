using Microsoft.UI.Dispatching;
using Tack.Core.Threading;

namespace Tack.App;

/// <summary>A one-shot <see cref="IUiTimer"/> over a WinUI <see cref="DispatcherQueueTimer"/>.</summary>
sealed class DispatcherUiTimer : IUiTimer
{
    readonly DispatcherQueueTimer _timer;

    public DispatcherUiTimer(DispatcherQueue queue, TimeSpan delay, Action tick)
    {
        _timer = queue.CreateTimer();
        _timer.Interval = delay;
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) => tick();
    }

    public void Start() => _timer.Start();

    public void Stop() => _timer.Stop();
}
