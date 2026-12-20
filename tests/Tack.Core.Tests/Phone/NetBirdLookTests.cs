using System.Net;
using Tack.Core.NetBird;
using Tack.Core.Phone;

namespace Tack.Core.Tests.Phone;

public class NetBirdLookTests
{
    static readonly NetBirdStatus Status = new(IPAddress.Parse("100.90.53.74"), "my-pc.netbird.cloud", []);

    [Theory]
    [InlineData("Connected")]
    [InlineData("Connecting")]
    [InlineData("Idle")]
    public void An_address_is_connected_whatever_the_word(string state) =>
        Assert.Equal(new NetBirdLook(NetBirdState.Connected, Status), NetBirdLook.Of(new DaemonStatus(state, true, Status)));

    [Theory]
    [InlineData("NeedsLogin", true, NetBirdState.SignIn)]
    [InlineData("LoginFailed", true, NetBirdState.SignIn)]
    [InlineData("SessionExpired", false, NetBirdState.SignIn)]
    [InlineData("Connected", false, NetBirdState.OtherAccount)]
    [InlineData("Connected", true, NetBirdState.Disconnected)]
    [InlineData("Connecting", false, NetBirdState.Disconnected)]
    [InlineData("Idle", true, NetBirdState.Disconnected)]
    [InlineData("", true, NetBirdState.Disconnected)]
    public void Without_an_address_the_word_says_why(string state, bool detailed, NetBirdState expected) =>
        Assert.Equal(new NetBirdLook(expected, null), NetBirdLook.Of(new DaemonStatus(state, detailed, null)));

    [Fact]
    public void The_same_state_and_status_are_the_same()
    {
        var connected = new NetBirdLook(NetBirdState.Connected, Status);

        Assert.True(connected.Same(connected with { Status = Status with { } }));
        Assert.False(connected.Same(connected with { Status = Status with { Fqdn = "renamed.netbird.cloud" } }));
        Assert.True(NetBirdLook.NotRunning.Same(new NetBirdLook(NetBirdState.NotRunning, null)));
        Assert.False(NetBirdLook.NotRunning.Same(NetBirdLook.Missing));
        Assert.False(connected.Same(null));
    }
}
