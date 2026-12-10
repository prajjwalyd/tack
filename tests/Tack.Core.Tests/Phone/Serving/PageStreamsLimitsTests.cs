using Tack.Core.Phone.Serving;
using static Tack.Core.Tests.Phone.Serving.Pages;

namespace Tack.Core.Tests.Phone.Serving;

/// <summary>How many pages may listen at once, and which give way.</summary>
public sealed class PageStreamsLimitsTests
{
    [Fact]
    public async Task A_third_page_from_one_device_ends_only_its_oldest()
    {
        using var streams = new PageStreams(TimeProvider.System);
        using var first = streams.Open("pixel", null, Listens)!;
        using var other = streams.Open("laptop", null, Listens)!;
        using var second = streams.Open("pixel", null, Listens)!;
        using var third = streams.Open("pixel", null, Listens)!;

        streams.PrintsChanged();

        Assert.Equal(PageEvents.Bye, await first.NextAsync(Cancel));
        Assert.Null(await first.NextAsync(Cancel));
        Assert.Equal(PageEvents.Change, await other.NextAsync(Cancel));
        Assert.Equal(PageEvents.Change, await second.NextAsync(Cancel));
        Assert.Equal(PageEvents.Change, await third.NextAsync(Cancel));
    }

    [Fact]
    public async Task Past_the_most_the_oldest_page_ends()
    {
        using var streams = new PageStreams(TimeProvider.System);
        var pages = Enumerable.Range(0, PageStreams.Most + 1).Select(n => streams.Open($"device-{n}", null, Listens)!).ToList();

        streams.PrintsChanged();

        Assert.Equal(PageEvents.Bye, await pages[0].NextAsync(Cancel));
        Assert.Null(await pages[0].NextAsync(Cancel));
        foreach (var page in pages.Skip(1))
        {
            Assert.Equal(PageEvents.Change, await page.NextAsync(Cancel));
        }
        pages.ForEach(p => p.Dispose());
    }

    [Fact]
    public async Task A_page_that_closed_frees_its_place()
    {
        using var streams = new PageStreams(TimeProvider.System);
        using var first = streams.Open("pixel", null, Listens)!;
        streams.Open("pixel", null, Listens)!.Dispose();
        using var next = streams.Open("pixel", null, Listens)!;

        streams.PrintsChanged();

        Assert.Equal(PageEvents.Change, await first.NextAsync(Cancel));
    }

    [Fact]
    public async Task Past_the_most_a_waiting_device_s_stream_goes_first()
    {
        using var streams = new PageStreams(TimeProvider.System);
        var allowed = Enumerable.Range(0, PageStreams.Most - 1).Select(n => streams.Open($"device-{n}", null, Listens)!).ToList();
        using var waiting = streams.Open("asking", LongWait, () => Task.FromResult(Listening.Waiting))!;

        using var last = streams.Open("latecomer", null, Listens)!;
        streams.PrintsChanged();

        Assert.Equal(PageEvents.Bye, await waiting.NextAsync(Cancel));
        Assert.Null(await waiting.NextAsync(Cancel));
        foreach (var page in allowed.Append(last))
        {
            Assert.Equal(PageEvents.Change, await page.NextAsync(Cancel));
        }
        allowed.ForEach(p => p.Dispose());
    }

    [Fact]
    public async Task A_waiting_device_is_refused_rather_than_end_an_allowed_one()
    {
        using var streams = new PageStreams(TimeProvider.System);
        var allowed = Enumerable.Range(0, PageStreams.Most).Select(n => streams.Open($"device-{n}", null, Listens)!).ToList();

        var refused = streams.Open("asking", LongWait, () => Task.FromResult(Listening.Waiting));
        streams.PrintsChanged();

        Assert.Null(refused);
        foreach (var page in allowed)
        {
            Assert.Equal(PageEvents.Change, await page.NextAsync(Cancel));
        }
        allowed.ForEach(p => p.Dispose());
    }

    [Fact]
    public async Task A_newer_waiting_device_pushes_out_an_older_waiting_one()
    {
        using var streams = new PageStreams(TimeProvider.System);
        var allowed = Enumerable.Range(0, PageStreams.Most - 1).Select(n => streams.Open($"device-{n}", null, Listens)!).ToList();
        using var older = streams.Open("asking", LongWait, () => Task.FromResult(Listening.Waiting))!;

        using var newer = streams.Open("asking-too", LongWait, () => Task.FromResult(Listening.Waiting));

        Assert.NotNull(newer);
        Assert.Equal(PageEvents.Bye, await older.NextAsync(Cancel));
        Assert.Null(await older.NextAsync(Cancel));
        allowed.ForEach(p => p.Dispose());
    }
}
