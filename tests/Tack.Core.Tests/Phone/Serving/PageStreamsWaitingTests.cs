using Tack.Core.Phone.Serving;
using static Tack.Core.Tests.Phone.Serving.Pages;

namespace Tack.Core.Tests.Phone.Serving;

/// <summary>The stream of a device waiting for the user's answer: only that answer, and an end when the wait lapses.</summary>
public sealed class PageStreamsWaitingTests
{
    [Fact]
    public async Task A_waiting_device_hears_nothing_of_the_prints_only_its_answer()
    {
        var listening = Listening.Waiting;
        using var streams = new PageStreams(TimeProvider.System);
        using var page = streams.Open("pixel", LongWait, () => Task.FromResult(listening))!;

        streams.PrintsChanged();
        Assert.False(await SendsAsync(page));

        listening = Listening.Allowed;
        streams.StandingChanged("pixel");
        Assert.Equal(PageEvents.Change, await page.NextAsync(Cancel));

        // Allowed now: it hears the prints too.
        streams.PrintsChanged();
        Assert.Equal(PageEvents.Change, await page.NextAsync(Cancel));
    }

    [Fact]
    public async Task A_waiting_device_turned_down_is_ended()
    {
        var listening = Listening.Waiting;
        using var streams = new PageStreams(TimeProvider.System);
        using var page = streams.Open("pixel", LongWait, () => Task.FromResult(listening))!;

        listening = Listening.No;
        streams.StandingChanged("pixel");

        Assert.Null(await page.NextAsync(Cancel));
    }

    [Fact]
    public async Task A_waiting_device_s_stream_ends_when_its_wait_lapses()
    {
        using var streams = new PageStreams(TimeProvider.System);
        using var page = streams.Open("pixel", TimeSpan.FromMilliseconds(50), () => Task.FromResult(Listening.Waiting))!;

        // A second past the lapse, so the gate has let it go too.
        Assert.False(await SendsAsync(page));
        Assert.Null(await NextAsync(page));
    }

    [Fact]
    public async Task A_device_allowed_before_its_wait_lapses_listens_on()
    {
        var listening = Listening.Waiting;
        using var streams = new PageStreams(TimeProvider.System);
        using var page = streams.Open("pixel", TimeSpan.FromMilliseconds(50), () => Task.FromResult(listening))!;

        listening = Listening.Allowed;
        streams.StandingChanged("pixel");
        Assert.Equal(PageEvents.Change, await page.NextAsync(Cancel));

        await Task.Delay(TimeSpan.FromSeconds(1.5), Cancel);
        streams.PrintsChanged();
        Assert.Equal(PageEvents.Change, await NextAsync(page));
    }
}
