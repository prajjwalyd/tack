using Tack.Core.Phone.Http;
using Tack.Core.Phone.Serving;

namespace Tack.Core.Tests.Phone.Serving;

/// <summary>What the tests of the pages' streams share.</summary>
static class Pages
{
    /// <summary>An allowed device, as every check finds it.</summary>
    public static readonly Func<Task<Listening>> Listens = () => Task.FromResult(Listening.Allowed);

    /// <summary>Long enough that a wait never lapses in a test.</summary>
    public static readonly TimeSpan LongWait = TimeSpan.FromMinutes(10);

    public static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>Whether <paramref name="page"/> is sent anything within a moment.</summary>
    public static async Task<bool> SendsAsync(IEventStream page)
    {
        using var moment = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        moment.CancelAfter(TimeSpan.FromMilliseconds(200));
        try
        {
            await page.NextAsync(moment.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>The next event, or null once the stream is over; fails the test if neither comes within a few seconds.</summary>
    public static async Task<byte[]?> NextAsync(IEventStream page)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        patience.CancelAfter(TimeSpan.FromSeconds(5));
        return await page.NextAsync(patience.Token);
    }
}
