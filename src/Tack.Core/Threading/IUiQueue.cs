namespace Tack.Core.Threading;

/// <summary>
/// The UI thread, as the services see it: work handed to it runs there, in the
/// order handed, and a timer fires there. It says nothing of which UI framework
/// (if any) runs the thread's message loop, so the services can run in a
/// process with none.
/// </summary>
public interface IUiQueue
{
    /// <summary>Whether this is the UI thread.</summary>
    bool HasThreadAccess { get; }

    /// <summary>
    /// Runs <paramref name="work"/> on the UI thread, after whatever was posted
    /// before it, even when posted from the UI thread itself. False when the
    /// thread is gone and the work will never run.
    /// </summary>
    bool Post(Action work);

    /// <summary>
    /// A one-shot timer that runs <paramref name="tick"/> on the UI thread
    /// <paramref name="delay"/> after each <see cref="IUiTimer.Start"/>. Made
    /// stopped. UI thread.
    /// </summary>
    IUiTimer CreateTimer(TimeSpan delay, Action tick);
}
