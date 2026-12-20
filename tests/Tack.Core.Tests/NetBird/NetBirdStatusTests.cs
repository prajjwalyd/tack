using System.Net;
using Tack.Core.NetBird;

namespace Tack.Core.Tests.NetBird;

public class NetBirdStatusTests
{
    static readonly Peer Pixel = new(IPAddress.Parse("100.90.1.2"), "pixel.netbird.cloud", "cGl4ZWw=");
    static readonly NetBirdStatus Me = new(IPAddress.Parse("100.90.53.74"), "my-pc.netbird.cloud", [Pixel]);

    [Fact]
    public void A_peer_is_found_by_its_address_and_named_by_its_first_label()
    {
        Assert.Equal("pixel", Me.PeerAt(IPAddress.Parse("100.90.1.2"))!.ShortName);
        Assert.Null(Me.PeerAt(IPAddress.Parse("192.168.1.20")));
    }

    [Fact]
    public void The_same_address_name_and_peers_are_the_same()
    {
        Assert.True(Me.Same(Me with { Peers = [Pixel with { }] }));
        Assert.False(Me.Same(Me with { Fqdn = "other.netbird.cloud" }));
        Assert.False(Me.Same(Me with { Peers = [] }));
        Assert.False(Me.Same(Me with { Ip = IPAddress.Parse("100.90.53.75") }));
        Assert.False(Me.Same(null));
    }

    [Theory]
    [InlineData("100.90.53.74", true)]
    [InlineData("100.90.53.74/16", true)]
    [InlineData(" 100.90.53.74 ", true)]
    [InlineData("1", false)]
    [InlineData("0x64.90.53.74", false)]
    [InlineData("100.90.53", false)]
    [InlineData("100.90.53.256", false)]
    [InlineData("fd00::1", false)]
    public void Only_a_plain_ipv4_address_counts(string text, bool valid) =>
        Assert.Equal(valid, NetBirdStatus.ParseIpv4(text) != null);
}
