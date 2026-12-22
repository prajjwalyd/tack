using System.Collections.Concurrent;
using Tack.Core.Threading;

namespace Tack.Services.Tests;

/// <summary>A thread that stands in for the UI thread: it runs what is posted, in order.</summary>
sealed class UiThread : IUiQueue, IDisposable
{
    readonly BlockingCollection<Action> _work = [];
    readonly Thread _thread;

    public UiThread()
    {
        _thread = new Thread(() =>
        {
            foreach (var work in _work.GetConsumingEnumerable())
            {
                work();
            }
        })
        { IsBackground = true };
        _thread.Start();
    }

    public bool HasThreadAccess => Thread.CurrentThread == _thread;

    /// <summary>False once it is closing, as the app's own queue answers then.</summary>
    public bool Post(Action work)
    {
        try
        {
            return _work.TryAdd(work);
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    public IUiTimer CreateTimer(TimeSpan delay, Action tick) => throw new NotSupportedException();

    public void Dispose()
    {
        _work.CompleteAdding();
        _thread.Join();
        _work.Dispose();
    }
}
