using System.Text;

namespace Tack.Core.NetBird;

/// <summary>
/// One status from the NetBird service, as its local API sends it (the
/// StatusResponse of NetBird's client/proto/daemon.proto): how the connection
/// stands and, when this Windows account may see it, this PC's address and
/// name and its peers. Only the fields Tack uses are read, by their numbers.
/// </summary>
/// <param name="State">The service's word: Idle, Connecting, Connected, NeedsLogin, LoginFailed or SessionExpired.</param>
/// <param name="Detailed">
/// The full status came with it. NetBird leaves it out for an account that
/// does not hold the connection: another Windows account connected it.
/// </param>
/// <param name="Status">This PC on the network and its peers; null while it has no address there.</param>
public sealed record DaemonStatus(string State, bool Detailed, NetBirdStatus? Status)
{
    /// <summary>Reads a StatusResponse. Throws <see cref="InvalidDataException"/> when it is not one.</summary>
    public static DaemonStatus Read(ReadOnlySpan<byte> message)
    {
        var (state, detailed, status) = (string.Empty, false, (NetBirdStatus?)null);
        var response = new ProtoReader(message);
        while (response.Next(out var field, out var value))
        {
            if (field == 1)
            {
                state = Encoding.UTF8.GetString(value);
            }
            else if (field == 2)
            {
                (detailed, status) = (true, ReadFull(value));
            }
        }
        return new DaemonStatus(state, detailed, status);
    }

    /// <summary>A FullStatus: this PC (field 3) and its peers (field 4).</summary>
    static NetBirdStatus? ReadFull(ReadOnlySpan<byte> message)
    {
        var (ip, fqdn) = (string.Empty, string.Empty);
        var peers = new List<Peer>();
        var full = new ProtoReader(message);
        while (full.Next(out var field, out var value))
        {
            if (field == 3)
            {
                (ip, fqdn, _) = ReadPeer(value, fqdnField: 4);
            }
            else if (field == 4 && ReadPeer(value, fqdnField: 9) is var (address, name, key)
                && key.Length > 0 && NetBirdStatus.ParseIpv4(address) is { } peerIp)
            {
                peers.Add(new Peer(peerIp, name, key));
            }
        }
        return NetBirdStatus.ParseOwnIpv4(ip) is { } me && fqdn.Length > 0 ? new NetBirdStatus(me, fqdn, peers) : null;
    }

    /// <summary>
    /// A LocalPeerState or a PeerState: the address (field 1), the key (field 2)
    /// and the name, which a LocalPeerState keeps in field 4 and a PeerState in
    /// field 9.
    /// </summary>
    static (string Ip, string Fqdn, string Key) ReadPeer(ReadOnlySpan<byte> message, int fqdnField)
    {
        var (ip, fqdn, key) = (string.Empty, string.Empty, string.Empty);
        var peer = new ProtoReader(message);
        while (peer.Next(out var field, out var value))
        {
            if (field == 1)
            {
                ip = Encoding.UTF8.GetString(value);
            }
            else if (field == 2)
            {
                key = Encoding.UTF8.GetString(value);
            }
            else if (field == fqdnField)
            {
                fqdn = Encoding.UTF8.GetString(value);
            }
        }
        return (ip, fqdn.TrimEnd('.'), key);
    }
}
