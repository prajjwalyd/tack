using System.Collections.Concurrent;
using Tack.Core.Diagnostics;
using Tack.Core.Threading;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Tack.Windows.Host;

/// <summary>
/// The UI thread as the services see it (<see cref="IUiQueue"/>), over
/// <see cref="MessageLoop"/> and Tack's hidden window: posted work waits in a
/// queue and one message to the window, however much is posted, runs it all
/// in order; a timer is a Windows timer on the window, killed the moment it
/// fires, so nothing repeats while Tack is idle. Work that fails is traced
/// and the loop carries on, as the window's own messages do. Made on the UI thread.
/// </summary>
public sealed unsafe class LoopQueue : IUiQueue
{
    /// <summary>WM_APP + 0x70: clear of the tray icon's WM_APP + 1 and the development messages.</summary>
    const uint WorkMessage = 0x8000 + 0x70;

    readonly HostWindow _host;
    readonly int _thread = Environment.CurrentManagedThreadId;
    readonly ConcurrentQueue<Action> _work = new();
    readonly Dictionary<nuint, LoopTimer> _timers = [];
    nuint _lastTimer;
    int _signalled;
    bool _closed;

    public LoopQueue(HostWindow host)
    {
        _host = host;
        host.Listen(WorkMessage, (_, _) => Drain());
        host.Listen(PInvoke.WM_TIMER, (id, _) => Fire(id));
    }

    public bool HasThreadAccess => Environment.CurrentManagedThreadId == _thread;

    public bool Post(Action work)
    {
        if (Volatile.Read(ref _closed))
        {
            return false;
        }
        _work.Enqueue(work);
        if (Interlocked.Exchange(ref _signalled, 1) == 0)
        {
            PInvoke.PostMessage((HWND)_host.Handle, WorkMessage, 0, 0);
        }
        return true;
    }

    public IUiTimer CreateTimer(TimeSpan delay, Action tick) => new LoopTimer(this, ++_lastTimer, delay, tick);

    /// <summary>The loop is ending: nothing posted runs from here on, nor anything still waiting.</summary>
    public void Close() => Volatile.Write(ref _closed, true);

    internal void Arm(LoopTimer timer, uint ms)
    {
        _timers[timer.Id] = timer;
        PInvoke.SetTimer((HWND)_host.Handle, timer.Id, ms, null);
    }

    internal void Disarm(LoopTimer timer)
    {
        if (_timers.Remove(timer.Id))
        {
            PInvoke.KillTimer((HWND)_host.Handle, timer.Id);
        }
    }

    /// <summary>Runs what was posted before this message, until the loop closes; work posted meanwhile asks for another.</summary>
    void Drain()
    {
        Volatile.Write(ref _signalled, 0);
        // Work run here may close the loop and let go of what the rest would use.
        for (var left = _work.Count; left > 0 && !Volatile.Read(ref _closed) && _work.TryDequeue(out var work); left--)
        {
            Run(work, "posted work");
        }
    }

    void Fire(nuint id)
    {
        if (_timers.GetValueOrDefault(id) is not { } timer)
        {
            return;
        }
        // One shot: the timer is gone before its work runs, so the work may start it again.
        Disarm(timer);
        Run(timer.Tick, "a timer");
    }

    static void Run(Action work, string what)
    {
        try
        {
            work();
        }
        catch (Exception e)
        {
            DevTrace.Write($"ui thread: {what} failed: {e}");
        }
    }
}
