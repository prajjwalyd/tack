using System.Diagnostics;
using Tack.Windows.NetBird;

namespace Tack.Windows.Tests.NetBird;

/// <summary>
/// Watching a real service from an alertable thread of the test's own. The
/// test never starts or stops a service: it watches one that always runs
/// (RPC, which Windows cannot run without) and one that is not there.
/// </summary>
public sealed class ServiceWatchTests
{
    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_running_service_answers_once_with_its_state_and_then_wakes_nothing()
    {
        using var loop = new AlertableLoop();
        var changes = 0;
        var watch = ServiceWatch.Start("RpcSs", loop, () => Interlocked.Increment(ref changes));
        await watch.Ready.WaitAsync(TimeSpan.FromSeconds(5), Cancel);

        // The first answer comes at once with the state as it is, which is no change.
        Assert.True(await Until(() => loop.Apcs == 1));
        await Task.Delay(1500, Cancel);
        Assert.Equal(1, loop.Apcs);
        Assert.Equal(0, Volatile.Read(ref changes));

        // Closed, the question asked again after that first answer brings none.
        watch.Dispose();
        await Task.Delay(500, Cancel);
        Assert.Equal(1, loop.Apcs);
        Assert.Equal(0, Volatile.Read(ref changes));
    }

    [Fact]
    public async Task A_service_that_is_not_there_is_ready_at_once_and_never_answers()
    {
        using var loop = new AlertableLoop();
        var changes = 0;
        using var watch = ServiceWatch.Start($"tack-test-no-such-service-{Guid.NewGuid():N}", loop, () => Interlocked.Increment(ref changes));
        await watch.Ready.WaitAsync(TimeSpan.FromSeconds(5), Cancel);

        await Task.Delay(500, Cancel);
        Assert.Equal(0, loop.Apcs);
        Assert.Equal(0, Volatile.Read(ref changes));
    }

    [Fact]
    public async Task Watches_made_and_closed_one_after_another_leave_nothing_waiting()
    {
        using var loop = new AlertableLoop();
        var changes = 0;
        for (var n = 0; n < 20; n++)
        {
            // Closed at once, at times before its first answer has run: that one runs as it closes.
            var watch = ServiceWatch.Start("RpcSs", loop, () => Interlocked.Increment(ref changes));
            await watch.Ready.WaitAsync(TimeSpan.FromSeconds(5), Cancel);
            watch.Dispose();
        }
        await Task.Delay(500, Cancel);
        var apcs = loop.Apcs;
        Assert.InRange(apcs, 0, 20);
        await Task.Delay(500, Cancel);
        Assert.Equal(apcs, loop.Apcs);
        Assert.Equal(0, Volatile.Read(ref changes));
    }

    static async Task<bool> Until(Func<bool> condition)
    {
        var clock = Stopwatch.StartNew();
        while (!condition() && clock.Elapsed < TimeSpan.FromSeconds(5))
        {
            await Task.Delay(10, Cancel);
        }
        return condition();
    }
}
