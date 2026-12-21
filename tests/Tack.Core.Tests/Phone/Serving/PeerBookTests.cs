using System.Net;
using Tack.Core.NetBird;
using Tack.Core.Phone.Serving;

namespace Tack.Core.Tests.Phone.Serving;

public class PeerBookTests
{
    static readonly IPAddress MyIp = IPAddress.Parse("100.90.0.1");
    static readonly Peer Pixel = new(IPAddress.Parse("100.90.0.2"), "pixel.netbird.cloud", "cGl4ZWw=");
    static readonly Peer Laptop = new(IPAddress.Parse("100.90.0.3"), "laptop.netbird.cloud", "bGFwdG9w");
    static readonly NetBirdStatus Me = new(MyIp, "my-pc.netbird.cloud", [Pixel]);
    static readonly NetBirdStatus WithLaptop = Me with { Peers = [Pixel, Laptop] };

    [Fact]
    public void A_listed_peer_is_found_with_this_pcs_status()
    {
        var book = new PeerBook(Me);

        Assert.Equal(new PeerMatch(Me, Pixel), book.Find(Pixel.Ip));
        Assert.Null(book.Find(Laptop.Ip));
    }

    [Fact]
    public void A_newer_status_is_used_from_then_on()
    {
        var book = new PeerBook(Me);

        book.Update(WithLaptop);

        Assert.Same(WithLaptop, book.Status);
        Assert.Equal(new PeerMatch(WithLaptop, Laptop), book.Find(Laptop.Ip));
    }

    [Fact]
    public void A_status_at_another_address_is_ignored()
    {
        var book = new PeerBook(Me);

        book.Update(WithLaptop with { Ip = IPAddress.Parse("100.90.0.9") });

        Assert.Same(Me, book.Status);
        Assert.Null(book.Find(Laptop.Ip));
    }

    [Fact]
    public void A_peer_gone_from_the_list_is_not_found()
    {
        var book = new PeerBook(WithLaptop);

        book.Update(Me);

        Assert.Null(book.Find(Laptop.Ip));
    }
}
