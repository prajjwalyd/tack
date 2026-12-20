using System.Collections.Concurrent;
using Tack.Core.Threading;
using Windows.Win32;

namespace Tack.Windows.Tests.NetBird;

/// <summary>
/// A thread of the test's own standing in for Tack's UI thread: it runs what
/// is posted, in order, and waits alertably in between, counting the APCs it
/// runs. It looks for posted work every few ms, as only a test may.
/// </summary>
sealed class AlertableLoop : IUiQueue, IDisposable
{
    /// <summary>SleepEx's answer when an APC ran.</summary>
    const uint IoCompletion = 0xC0;

    readonly ConcurrentQueue<Action> _work = new();
    readonly Thread _thread;
    volatile bool _stopping;
    int _apcs;

    public AlertableLoop()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "alertable loop" };
        _thread.Start();
    }

    /// <summary>How many APCs the thread has run.</summary>
    public int Apcs => Volatile.Read(ref _apcs);

    public bool HasThreadAccess => Thread.CurrentThread == _thread;

    public bool Post(Action work)
    {
        _work.Enqueue(work);
        return true;
    }

    public IUiTimer CreateTimer(TimeSpan delay, Action tick) => throw new NotSupportedException();

    /// <summary>Runs what was posted before it, then ends the thread.</summary>
    public void Dispose()
    {
        using var done = new ManualResetEventSlim();
        Post(done.Set);
        done.Wait(TimeSpan.FromSeconds(5));
        _stopping = true;
        _thread.Join();
    }

    void Run()
    {
        while (!_stopping)
        {
            while (_work.TryDequeue(out var work))
            {
                work();
            }
            if (PInvoke.SleepEx(10, true) == IoCompletion)
            {
                Interlocked.Increment(ref _apcs);
            }
        }
    }
}
