using System.Net.Sockets;
using Tack.Core.Phone.Http;

namespace Tack.Windows.Tests.Phone;

/// <summary>A stream of events on one connection over loopback, as the server sends it.</summary>
public sealed class EventStreamTests
{
    const string Csp = "default-src 'none'";
    const string Change = "data: change\n\n";

    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Events_follow_a_head_with_no_length_until_the_stream_ends()
    {
        using var pair = await Loopback.OpenAsync("GET /api/events HTTP/1.1\r\n\r\n");
        await pair.Server.ReadHeadAsync();
        var events = new FakeEvents();

        var sending = pair.Server.SendAsync(PhoneResponse.Stream(events), Csp);
        events.Send(Change);
        var first = await PhoneClient.ReadUntilAsync(pair.Client, Change);
        events.Send(Change);
        var second = await PhoneClient.ReadUntilAsync(pair.Client, Change);
        events.End();

        Assert.True(await sending);
        Assert.Equal(ResponseHead.Text(PhoneResponse.Stream(events), Csp) + Change, first);
        Assert.DoesNotContain("Content-Length", first, StringComparison.Ordinal);
        Assert.Equal(Change, second);
        await events.Disposed.WaitAsync(PhoneClient.Patience, Cancel);
    }

    [Fact]
    public async Task A_stream_ends_when_the_client_goes()
    {
        using var pair = await Loopback.OpenAsync("GET /api/events HTTP/1.1\r\n\r\n");
        await pair.Server.ReadHeadAsync();
        var events = new FakeEvents();
        var sending = pair.Server.SendAsync(PhoneResponse.Stream(events), Csp);
        await PhoneClient.ReadUntilAsync(pair.Client, "\r\n\r\n");

        pair.Client.Shutdown(SocketShutdown.Send);

        Assert.False(await sending.WaitAsync(PhoneClient.Patience, Cancel));
        await events.Disposed.WaitAsync(PhoneClient.Patience, Cancel);
    }
}
