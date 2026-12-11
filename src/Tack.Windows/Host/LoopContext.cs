using Tack.Core.Threading;

namespace Tack.Windows.Host;

/// <summary>
/// The UI thread's <see cref="SynchronizationContext"/> over its
/// <see cref="IUiQueue"/>, so an <c>await</c> begun on the UI thread carries
/// on there, as it did under WinUI's dispatcher.
/// </summary>
public sealed class LoopContext(IUiQueue queue) : SynchronizationContext
{
    public override void Post(SendOrPostCallback d, object? state) => queue.Post(() => d(state));

    public override void Send(SendOrPostCallback d, object? state)
    {
        if (queue.HasThreadAccess)
        {
            d(state);
            return;
        }
        using var done = new ManualResetEventSlim();
        Exception? failure = null;
        var posted = queue.Post(() =>
        {
            try
            {
                d(state);
            }
            catch (Exception e)
            {
                failure = e;
            }
            finally
            {
                done.Set();
            }
        });
        // A loop that has closed would never run it, and the wait would never end.
        if (!posted)
        {
            throw new InvalidOperationException("the UI thread's loop has ended");
        }
        done.Wait();
        if (failure is not null)
        {
            throw new InvalidOperationException("work sent to the UI thread failed", failure);
        }
    }

    public override SynchronizationContext CreateCopy() => this;
}
