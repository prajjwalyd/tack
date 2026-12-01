using System.Collections.Concurrent;
using System.IO.Pipes;
using Tack.Link.FromSettings;
using Tack.Link.FromTack;

namespace Tack.Link.Tests;

public class PeerTests
{
    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Both_sides_hear_each_other_in_order_until_one_closes()
    {
        var name = $"tack-link-test-{Guid.NewGuid():N}";
        using var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        await Task.WhenAll(server.WaitForConnectionAsync(Cancel), client.ConnectAsync(Cancel));

        var tack = new LinkPeer(server);
        var settings = new LinkPeer(client);
        var heardByTack = new ConcurrentQueue<LinkMessage>();
        var heardBySettings = new ConcurrentQueue<LinkMessage>();
        var answered = new TaskCompletionSource();
        var tackRuns = tack.RunAsync(m =>
        {
            heardByTack.Enqueue(m);
            if (m is CheckForUpdate check)
            {
                tack.Send(new UpdateAnswer(check.Ask, null));
            }
        }, Cancel);
        var settingsRuns = settings.RunAsync(m =>
        {
            heardBySettings.Enqueue(m);
            answered.TrySetResult();
        }, Cancel);

        settings.Send(new HoldBoard(true));
        settings.Send(new SetSwitch(SettingSwitch.Sound, false));
        settings.Send(new CheckForUpdate(3));
        await answered.Task.WaitAsync(TimeSpan.FromSeconds(10), Cancel);
        await settings.FinishAsync();
        client.Dispose();
        await tackRuns.WaitAsync(TimeSpan.FromSeconds(10), Cancel);
        await settingsRuns.WaitAsync(TimeSpan.FromSeconds(10), Cancel);

        Assert.Equal([new HoldBoard(true), new SetSwitch(SettingSwitch.Sound, false), new CheckForUpdate(3)], heardByTack);
        Assert.Equal([new UpdateAnswer(3, null)], heardBySettings);
        Assert.False(tack.Send(new CloseSettings()));
    }

    [Fact]
    public async Task A_last_message_reaches_the_other_side_before_the_close()
    {
        var name = $"tack-link-test-{Guid.NewGuid():N}";
        using var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        await Task.WhenAll(server.WaitForConnectionAsync(Cancel), client.ConnectAsync(Cancel));
        var tack = new LinkPeer(server);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        var tackRuns = tack.RunAsync(_ => { }, stop.Token);

        // A pipe made without a buffer finishes a write only once the other side reads it.
        var reading = LinkFrames.ReadAsync(client, Cancel);
        tack.Send(new CloseSettings());
        await tack.FinishAsync().WaitAsync(TimeSpan.FromSeconds(10), Cancel);
        var last = await reading;
        server.Disconnect();
        await stop.CancelAsync();
        await tackRuns.WaitAsync(TimeSpan.FromSeconds(10), Cancel);

        Assert.Equal(new CloseSettings(), last);
        Assert.False(tack.Send(new CloseSettings()));
    }
}
