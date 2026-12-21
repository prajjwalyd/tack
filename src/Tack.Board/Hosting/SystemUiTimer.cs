using Tack.Core.Threading;
using Windows.System;

namespace Tack.Board.Hosting;

/// <summary>A one-shot <see cref="IUiTimer"/> over a Windows.System <see cref="DispatcherQueueTimer"/>.</summary>
sealed class SystemUiTimer : IUiTimer
{
    readonly DispatcherQueueTimer _timer;

    public SystemUiTimer(DispatcherQueue queue, TimeSpan delay, Action tick)
    {
        _timer = queue.CreateTimer();
        _timer.Interval = delay;
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) => tick();
    }

    public void Start()
    {
        _timer.Stop();
        _timer.Start();
    }

    public void Stop() => _timer.Stop();
}
