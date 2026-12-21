using System.Net;
using Tack.Core.NetBird;

namespace Tack.Core.Tests.NetBird;

public class DaemonStatusTests
{
    static readonly byte[] Connected = Proto.Status("Connected", Proto.Full(
        "100.90.53.74/16", "my-pc.netbird.cloud.",
        Proto.Peer("100.90.1.2", "cGl4ZWw=", "pixel.netbird.cloud"),
        Proto.Peer("100.90.1.3", "amV0c29u", "jetson.example.org.", "Connected")));

    [Fact]
    public void Reads_this_pc_and_its_peers()
    {
        var read = DaemonStatus.Read(Connected);

        Assert.Equal(("Connected", true), (read.State, read.Detailed));
        var status = read.Status!;
        Assert.Equal(IPAddress.Parse("100.90.53.74"), status.Ip);
        Assert.Equal("my-pc.netbird.cloud", status.Fqdn);
        Assert.Equal(
            [new Peer(IPAddress.Parse("100.90.1.2"), "pixel.netbird.cloud", "cGl4ZWw="),
                new Peer(IPAddress.Parse("100.90.1.3"), "jetson.example.org", "amV0c29u")],
            status.Peers);
    }

    [Fact]
    public void Without_the_full_status_it_is_not_detailed()
    {
        var read = DaemonStatus.Read(Proto.Status("Connected"));

        Assert.Equal(new DaemonStatus("Connected", false, null), read);
    }

    [Theory]
    [InlineData("", "my-pc.netbird.cloud")]
    [InlineData("100.90.53.74/16", "")]
    [InlineData("fd00::1", "my-pc.netbird.cloud")]
    [InlineData("0.0.0.0", "my-pc.netbird.cloud")]
    public void Without_an_address_and_a_name_there_is_no_status(string ip, string fqdn)
    {
        var read = DaemonStatus.Read(Proto.Status("Connecting", Proto.Full(ip, fqdn)));

        Assert.Equal(new DaemonStatus("Connecting", true, null), read);
    }

    [Fact]
    public void A_peer_without_a_key_or_a_plain_address_is_left_out()
    {
        var read = DaemonStatus.Read(Proto.Status("Connected", Proto.Full(
            "100.90.53.74", "my-pc.netbird.cloud",
            Proto.Peer("100.90.1.2", "", "nokey.netbird.cloud"),
            Proto.Peer("100.090.1.3", "b2N0YWw=", "octal.netbird.cloud"),
            Proto.Peer("100.90.1.4", "cGl4ZWw=", "pixel.netbird.cloud"))));

        Assert.Equal(["pixel.netbird.cloud"], read.Status!.Peers.Select(p => p.Fqdn));
    }

    [Fact]
    public void Fields_it_does_not_read_are_stepped_over()
    {
        byte[] message = [.. Proto.Fixed64(7), .. Proto.Number(9, ulong.MaxValue), .. Connected, .. Proto.Fixed32(12), .. Proto.Field(40, "later")];

        Assert.Equal(DaemonStatus.Read(Connected).Status!.Peers, DaemonStatus.Read(message).Status!.Peers);
    }

    [Fact]
    public void A_message_cut_short_is_not_read()
    {
        Assert.Throws<InvalidDataException>(() => DaemonStatus.Read(Connected.AsSpan(0, Connected.Length - 3)));
        Assert.Throws<InvalidDataException>(() => DaemonStatus.Read([0x08, 0x80]));
        Assert.Throws<InvalidDataException>(() => DaemonStatus.Read([0x0b]));
    }
}
