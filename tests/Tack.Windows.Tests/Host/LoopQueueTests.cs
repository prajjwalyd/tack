using Tack.Windows.Host;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Tests.Host;

[Collection("HostWindow")]
public sealed class LoopQueueTests
{
    [Fact]
    public void Work_runs_in_order_until_the_loop_closes_and_none_after()
    {
        using var host = new HostWindow();
        var queue = new LoopQueue(host);
        var ran = new List<int>();
        queue.Post(() => ran.Add(1));
        queue.Post(() =>
        {
            ran.Add(2);
            queue.Close();
        });
        queue.Post(() => ran.Add(3));
        Pump(host);
        Assert.Equal([1, 2], ran);
        Assert.False(queue.Post(() => ran.Add(4)));
        Pump(host);
        Assert.Equal([1, 2], ran);
    }

    [Fact]
    public void Sending_to_a_closed_loop_fails_rather_than_waiting_for_ever()
    {
        using var host = new HostWindow();
        var queue = new LoopQueue(host);
        var context = new LoopContext(queue);
        queue.Close();
        var cancel = TestContext.Current.CancellationToken;
        var send = Task.Run(() => context.Send(_ => { }, null), cancel);
        // Without its own failure, it would still be waiting when the wait gives up.
        var failed = Assert.Throws<AggregateException>(() => send.Wait(TimeSpan.FromSeconds(5), cancel));
        Assert.IsType<InvalidOperationException>(failed.InnerException);
    }

    /// <summary>Dispatches every message waiting for the host window, as the message loop would.</summary>
    static unsafe void Pump(HostWindow host)
    {
        MSG msg;
        while (PInvoke.PeekMessage(&msg, (HWND)host.Handle, 0, 0, PEEK_MESSAGE_REMOVE_TYPE.PM_REMOVE))
        {
            PInvoke.DispatchMessage(&msg);
        }
    }
}
