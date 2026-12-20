using System.Diagnostics;
using System.Threading.Channels;
using Tack.Core.Phone;
using Tack.Core.Tests.NetBird;
using Tack.Windows.NetBird;

namespace Tack.Windows.Tests.NetBird;

/// <summary>Following a stand-in NetBird service (<see cref="FakeDaemon"/>) on a pipe of the test's own.</summary>
public sealed class NetBirdFollowTests
{
    /// <summary>A service name no PC has, so the follow finds NetBird not installed once the pipe is gone.</summary>
    const string NoService = "tack-test-no-such-service";

    static readonly byte[] Connected = Proto.Status("Connected", Proto.Full(
        "100.90.53.74/16", "my-pc.netbird.cloud", Proto.Peer("100.90.1.2", "cGl4ZWw=", "pixel.netbird.cloud")));

    static readonly byte[] Renamed = Proto.Status("Connected", Proto.Full(
        "100.90.53.74/16", "renamed.netbird.cloud", Proto.Peer("100.90.1.2", "cGl4ZWw=", "pixel.netbird.cloud")));

    static readonly byte[] Down = Proto.Status("Idle", Proto.Full("", ""));

    readonly Channel<NetBirdLook> _told = Channel.CreateUnbounded<NetBirdLook>();

    static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_first_status_comes_at_once_and_then_each_change()
    {
        await using var daemon = await FakeDaemon.StartAsync();
        daemon.Status = Connected;
        using var follow = Follow(daemon.Pipe);

        Assert.Equal("my-pc.netbird.cloud", (await NextAsync()).Status!.Fqdn);
        daemon.Push(Renamed);
        Assert.Equal("renamed.netbird.cloud", (await NextAsync()).Status!.Fqdn);
        daemon.Push(Down);
        Assert.Equal(new NetBirdLook(NetBirdState.Disconnected, null), await NextAsync());
    }

    [Fact]
    public async Task A_status_that_says_the_same_again_is_not_told()
    {
        await using var daemon = await FakeDaemon.StartAsync();
        daemon.Status = Connected;
        using var follow = Follow(daemon.Pipe);
        await NextAsync();

        daemon.Push(Proto.Status("Connected", Proto.Full(
            "100.90.53.74/16", "my-pc.netbird.cloud", Proto.Peer("100.90.1.2", "cGl4ZWw=", "pixel.netbird.cloud", "Connected"))));
        daemon.Push(Down);

        Assert.Equal(NetBirdState.Disconnected, (await NextAsync()).State);
    }

    [Fact]
    public async Task A_service_that_stops_is_told_and_followed_again_once_it_is_back()
    {
        var daemon = await FakeDaemon.StartAsync();
        daemon.Status = Connected;
        using var follow = Follow(daemon.Pipe);
        await NextAsync();

        await daemon.StopAsync();
        await daemon.DisposeAsync();
        Assert.Equal(NetBirdLook.Missing, await NextAsync());

        await using var back = await FakeDaemon.StartAsync(daemon.Pipe);
        back.Status = Renamed;
        follow.Wake();
        Assert.Equal("renamed.netbird.cloud", (await NextAsync()).Status!.Fqdn);
    }

    [Fact]
    public async Task Another_accounts_connection_is_told_from_one_look()
    {
        await using var daemon = await FakeDaemon.StartAsync();
        daemon.Status = Proto.Status("Connected");
        daemon.Refuse = 7;
        using var follow = Follow(daemon.Pipe);

        Assert.Equal(new NetBirdLook(NetBirdState.OtherAccount, null), await NextAsync());
        Assert.Equal(0, daemon.Following);
    }

    [Fact]
    public async Task Disposing_ends_the_stream()
    {
        await using var daemon = await FakeDaemon.StartAsync();
        daemon.Status = Connected;
        var follow = Follow(daemon.Pipe);
        await NextAsync();
        Assert.Equal(1, daemon.Following);

        follow.Dispose();

        var clock = Stopwatch.StartNew();
        while (daemon.Following > 0 && clock.Elapsed < TimeSpan.FromSeconds(5))
        {
            await Task.Delay(20, Cancel);
        }
        Assert.Equal(0, daemon.Following);
    }

    [Fact]
    public async Task A_change_is_told_within_milliseconds()
    {
        await using var daemon = await FakeDaemon.StartAsync();
        daemon.Status = Down;
        using var follow = Follow(daemon.Pipe);
        await NextAsync();

        var took = new List<double>();
        for (var n = 0; n < 21; n++)
        {
            var clock = Stopwatch.StartNew();
            daemon.Push(n % 2 == 0 ? Connected : Down);
            await NextAsync();
            took.Add(clock.Elapsed.TotalMilliseconds);
        }

        took.Sort();
        TestContext.Current.TestOutputHelper?.WriteLine($"push to told: median {took[10]:0.00} ms, most {took[^1]:0.00} ms");
        Assert.True(took[10] < 100, $"median {took[10]} ms");
    }

    [Fact]
    public async Task One_look_reads_the_status_or_says_no_service_answers()
    {
        await using var daemon = await FakeDaemon.StartAsync();
        daemon.Status = Proto.Status("NeedsLogin");

        Assert.Equal(new NetBirdLook(NetBirdState.SignIn, null), await NetBirdDaemon.LookAsync(daemon.Pipe, NoService));
        Assert.Equal(NetBirdLook.Missing, await NetBirdDaemon.LookAsync($"tack-test-nothing-{Guid.NewGuid():N}", NoService));
    }

    NetBirdFollow Follow(string pipe) => new(look => _told.Writer.TryWrite(look), pipe, NoService, null);

    async Task<NetBirdLook> NextAsync()
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        patience.CancelAfter(TimeSpan.FromSeconds(5));
        return await _told.Reader.ReadAsync(patience.Token);
    }
}
