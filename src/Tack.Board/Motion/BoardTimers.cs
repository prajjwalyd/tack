using Tack.Core.Threading;

namespace Tack.Board.Motion;

/// <summary>
/// One-shot timers for the board's choreography (a pin-on after the room is
/// made, a tock as the pin lands, a notice going away), on the UI thread, as
/// the XAML board's. The board cancels them all as it tucks, so nothing wakes
/// while it is away. UI thread only.
/// </summary>
sealed class BoardTimers(IUiQueue ui)
{
    readonly HashSet<IUiTimer> _pending = [];

    /// <summary>Timers waiting to run.</summary>
    public int Pending => _pending.Count;

    /// <summary>Runs <paramref name="run"/> once, <paramref name="ms"/> from now (already scaled for the speed if it is class A).</summary>
    public IUiTimer Later(double ms, Action run)
    {
        IUiTimer? timer = null;
        timer = ui.CreateTimer(TimeSpan.FromMilliseconds(Math.Max(0, ms)), () =>
        {
            if (_pending.Remove(timer!))
            {
                run();
            }
        });
        _pending.Add(timer);
        timer.Start();
        return timer;
    }

    /// <summary>Stops <paramref name="timer"/> if it has not run; null or a timer already run does nothing.</summary>
    public void Cancel(IUiTimer? timer)
    {
        if (timer is not null && _pending.Remove(timer))
        {
            timer.Stop();
        }
    }

    public void CancelAll()
    {
        foreach (var timer in _pending)
        {
            timer.Stop();
        }
        _pending.Clear();
    }
}
