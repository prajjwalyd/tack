using System.Text;
using Tack.Core.Phone.Http;
using Tack.Core.Phone.Serving;

namespace Tack.Core.Tests.Phone.Serving;

public sealed class PageStreamsTests
{
    static readonly Func<Task<bool>> Listens = () => Task.FromResult(true);

    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public void A_change_is_one_message_that_says_change() =>
        Assert.Equal("data: change\n\n", Encoding.UTF8.GetString(ChangeEvent.Bytes));

    [Fact]
    public async Task A_change_reaches_every_page()
    {
        using var streams = new PageStreams();
        using var pixel = streams.Open("pixel", Listens);
        using var laptop = streams.Open("laptop", Listens);

        streams.Changed();

        Assert.Equal(ChangeEvent.Bytes, await pixel.NextAsync(Cancel));
        Assert.Equal(ChangeEvent.Bytes, await laptop.NextAsync(Cancel));
    }

    [Fact]
    public async Task Changes_before_a_page_is_told_are_one_event()
    {
        using var streams = new PageStreams();
        using var page = streams.Open("pixel", Listens);

        streams.Changed();
        streams.Changed();
        streams.Changed();

        Assert.Equal(ChangeEvent.Bytes, await page.NextAsync(Cancel));
        Assert.False(await SendsAsync(page));
    }

    [Fact]
    public async Task Without_a_change_a_page_is_sent_nothing()
    {
        using var streams = new PageStreams();
        using var page = streams.Open("pixel", Listens);

        Assert.False(await SendsAsync(page));
    }

    [Fact]
    public async Task A_device_that_may_no_longer_listen_is_ended_not_told()
    {
        var listens = true;
        using var streams = new PageStreams();
        using var page = streams.Open("pixel", () => Task.FromResult(listens));

        listens = false;
        streams.Changed();

        Assert.Null(await page.NextAsync(Cancel));
    }

    [Fact]
    public async Task A_third_page_from_one_device_ends_only_its_oldest()
    {
        using var streams = new PageStreams();
        using var first = streams.Open("pixel", Listens);
        using var other = streams.Open("laptop", Listens);
        using var second = streams.Open("pixel", Listens);
        using var third = streams.Open("pixel", Listens);

        streams.Changed();

        Assert.Null(await first.NextAsync(Cancel));
        Assert.Equal(ChangeEvent.Bytes, await other.NextAsync(Cancel));
        Assert.Equal(ChangeEvent.Bytes, await second.NextAsync(Cancel));
        Assert.Equal(ChangeEvent.Bytes, await third.NextAsync(Cancel));
    }

    [Fact]
    public async Task Past_the_most_the_oldest_page_ends()
    {
        using var streams = new PageStreams();
        var pages = Enumerable.Range(0, PageStreams.Most + 1).Select(n => streams.Open($"device-{n}", Listens)).ToList();

        streams.Changed();

        Assert.Null(await pages[0].NextAsync(Cancel));
        foreach (var page in pages.Skip(1))
        {
            Assert.Equal(ChangeEvent.Bytes, await page.NextAsync(Cancel));
        }
        pages.ForEach(p => p.Dispose());
    }

    [Fact]
    public async Task A_page_that_closed_frees_its_place()
    {
        using var streams = new PageStreams();
        using var first = streams.Open("pixel", Listens);
        streams.Open("pixel", Listens).Dispose();
        using var next = streams.Open("pixel", Listens);

        streams.Changed();

        Assert.Equal(ChangeEvent.Bytes, await first.NextAsync(Cancel));
    }

    [Fact]
    public async Task Stopping_ends_every_page_and_any_opened_after()
    {
        var streams = new PageStreams();
        using var page = streams.Open("pixel", Listens);
        streams.Changed();

        streams.Dispose();
        using var late = streams.Open("laptop", Listens);

        // The change not yet sent goes with it.
        Assert.Null(await page.NextAsync(Cancel));
        Assert.Null(await late.NextAsync(Cancel));
    }

    [Fact]
    public async Task A_page_that_goes_stops_waiting()
    {
        using var streams = new PageStreams();
        using var page = streams.Open("pixel", Listens);
        using var gone = new CancellationTokenSource();

        var next = page.NextAsync(gone.Token);
        await gone.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => next);
    }

    /// <summary>Whether <paramref name="page"/> is sent anything within a moment.</summary>
    static async Task<bool> SendsAsync(IEventStream page)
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
}
