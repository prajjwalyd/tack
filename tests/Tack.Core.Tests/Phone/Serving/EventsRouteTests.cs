using Tack.Core.NetBird;
using Tack.Core.Phone;
using Tack.Core.Phone.Serving;
using static Tack.Core.Tests.Phone.Serving.PhoneBench;

namespace Tack.Core.Tests.Phone.Serving;

public sealed class EventsRouteTests
{
    /// <summary>What EventSource asks for; the page's EventSource sends no Origin and no X-Tack.</summary>
    static readonly KeyValuePair<string, string> Stream = Header("Accept", "text/event-stream");

    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_allowed_device_listens_and_hears_each_change()
    {
        var bench = new PhoneBench();
        bench.Host.Allowed.Add(PixelKey);

        var response = await bench.Get("/api/events", Stream);
        using var events = response.Events!;
        bench.Streams.PrintsChanged();

        Assert.Equal((200, "text/event-stream"), (response.Status, response.ContentType));
        Assert.Equal(PageEvents.Change, await events.NextAsync(Cancel));
    }

    [Fact]
    public async Task A_device_waiting_for_its_answer_listens_without_being_asked_about()
    {
        var bench = new PhoneBench();
        bench.Host.Waiting[PixelKey] = TimeSpan.FromMinutes(10);

        var response = await bench.Get("/api/events", Stream);
        using var events = response.Events!;

        Assert.Equal(200, response.Status);
        Assert.Empty(bench.Host.Admitted);
    }

    [Fact]
    public async Task A_waiting_device_s_stream_ends_when_its_request_lapses()
    {
        var bench = new PhoneBench();
        bench.Host.Waiting[PixelKey] = TimeSpan.FromMilliseconds(50);
        using var events = (await bench.Get("/api/events", Stream)).Events!;

        bench.Host.Waiting.Remove(PixelKey);

        Assert.Null(await Pages.NextAsync(events));
    }

    [Fact]
    public async Task A_waiting_device_is_refused_when_allowed_devices_fill_every_place()
    {
        var bench = new PhoneBench();
        bench.Host.Waiting[PixelKey] = Pages.LongWait;
        var allowed = Enumerable.Range(0, PageStreams.Most)
            .Select(n => bench.Streams.Open($"device-{n}", null, Pages.Listens)!).ToList();

        var response = await bench.Get("/api/events", Stream);

        Assert.Equal(403, response.Status);
        Assert.Null(response.Events);
        allowed.ForEach(p => p.Dispose());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Any_other_device_is_forbidden_and_never_asked_about(bool ours)
    {
        var bench = new PhoneBench();
        bench.Host.AdmitSays = new Verdict.Waiting(true, "0042");

        var response = ours ? await bench.Get("/api/events", Stream, Ours) : await bench.Get("/api/events", Stream);

        Assert.Equal((403, 0), (response.Status, response.Body.Length));
        Assert.Null(response.Events);
        Assert.Empty(bench.Host.Admitted);
    }

    [Theory]
    [InlineData("image/avif,image/webp,*/*", null, null)]
    [InlineData("text/event-stream", "no-cors", "cross-site")]
    [InlineData("text/event-stream", "cors", "cross-site")]
    [InlineData("text/event-stream", "navigate", "same-origin")]
    [InlineData("text/event-stream", "no-cors", null)]
    [InlineData("text/event-stream", null, "same-site")]
    [InlineData(null, null, null)]
    public async Task Only_what_this_page_s_EventSource_sends_may_listen(string? accept, string? mode, string? site)
    {
        var bench = new PhoneBench();
        bench.Host.Allowed.Add(PixelKey);
        using var own = (await bench.Get("/api/events", Stream, Header("Sec-Fetch-Mode", "cors"), Header("Sec-Fetch-Site", "same-origin"))).Events!;
        KeyValuePair<string, string>[] headers =
        [
            .. accept is null ? [] : new[] { Header("Accept", accept) },
            .. mode is null ? [] : new[] { Header("Sec-Fetch-Mode", mode) },
            .. site is null ? [] : new[] { Header("Sec-Fetch-Site", site) },
        ];

        var other = await bench.Get("/api/events", headers);
        bench.Streams.PrintsChanged();

        Assert.Equal((403, null), (other.Status, other.Events));
        Assert.Equal(PageEvents.Change, await own.NextAsync(Cancel));
    }

    [Fact]
    public async Task Another_site_or_another_name_cannot_listen()
    {
        var bench = new PhoneBench();
        bench.Host.Allowed.Add(PixelKey);

        var origin = await bench.Get("/api/events", Stream, Header("Origin", "http://evil.example"));
        var host = await bench.Get("/api/events", Stream, Header("Host", "evil.example:7717"));

        Assert.Equal((403, 421), (origin.Status, host.Status));
        Assert.Null(origin.Events);
        Assert.Null(host.Events);
    }

    [Fact]
    public async Task A_device_removed_while_listening_is_ended_at_the_next_change()
    {
        var bench = new PhoneBench();
        bench.Host.Allowed.Add(PixelKey);
        using var events = (await bench.Get("/api/events", Stream)).Events!;

        bench.Host.Allowed.Remove(PixelKey);
        bench.Streams.StandingChanged(PixelKey);

        Assert.Null(await events.NextAsync(Cancel));
    }

    [Fact]
    public async Task A_waiting_device_hears_only_its_answer_then_every_change()
    {
        var bench = new PhoneBench();
        bench.Host.Waiting[PixelKey] = TimeSpan.FromMinutes(10);
        using var events = (await bench.Get("/api/events", Stream)).Events!;

        // The board's prints are none of its business yet.
        bench.Streams.PrintsChanged();
        using (var moment = CancellationTokenSource.CreateLinkedTokenSource(Cancel))
        {
            moment.CancelAfter(TimeSpan.FromMilliseconds(200));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => events.NextAsync(moment.Token));
        }

        bench.Host.Waiting.Remove(PixelKey);
        bench.Host.Allowed.Add(PixelKey);
        bench.Streams.StandingChanged(PixelKey);
        Assert.Equal(PageEvents.Change, await events.NextAsync(Cancel));

        bench.Streams.PrintsChanged();
        Assert.Equal(PageEvents.Change, await events.NextAsync(Cancel));
    }

    [Fact]
    public async Task Each_event_looks_at_netbird_again_when_the_list_is_old()
    {
        var looks = 0;
        var moved = Me with { Peers = [Pixel with { Key = "b3RoZXI=" }] };
        var time = new ManualTime();
        var peers = new PeerBook(Me, () => { looks++; return Task.FromResult<NetBirdStatus?>(moved); }, time);
        var host = new FakeHost();
        host.Allowed.Add(PixelKey);
        using var streams = new PageStreams(TimeProvider.System);
        var routes = new PhoneRoutes(host, PageFiles, peers, new(time), streams);
        var response = await routes.HandleAsync(Request("GET", "/api/events", Stream), FakeBody.None, new PeerMatch(Me, Pixel));
        using var events = response.Events!;

        time.Advance(PeerBook.FreshFor);
        streams.PrintsChanged();

        // The address is another device's now: it is told nothing.
        Assert.Null(await events.NextAsync(Cancel));
        Assert.Equal(1, looks);
    }
}
