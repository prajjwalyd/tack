using System.Globalization;
using System.Net;

namespace Tack.Core.NetBird;

/// <summary>
/// What Tack needs of NetBird's status: this device's address and name on the
/// NetBird network, and the peers it can see.
/// </summary>
/// <param name="Ip">This device's NetBird address, e.g. 100.90.53.74.</param>
/// <param name="Fqdn">Its NetBird name. Never assumed to end in netbird.cloud: self-hosted networks have their own domain.</param>
public sealed record NetBirdStatus(IPAddress Ip, string Fqdn, IReadOnlyList<Peer> Peers)
{
    /// <summary>The peer at <paramref name="ip"/>, if NetBird lists it.</summary>
    public Peer? PeerAt(IPAddress ip) => Peers.FirstOrDefault(p => p.Ip.Equals(ip));

    /// <summary>Whether <paramref name="other"/> says the same: the address, the name and the same peers in the same order.</summary>
    public bool Same(NetBirdStatus? other) =>
        other is not null && Ip.Equals(other.Ip) && Fqdn == other.Fqdn && Peers.SequenceEqual(other.Peers);

    /// <summary>
    /// "100.90.53.74/16" or "100.90.53.74" to the address: four plain decimal
    /// numbers only, as Tack 0.2 read it. Anything else is null.
    /// </summary>
    public static IPAddress? ParseIpv4(string text)
    {
        var parts = text.Split('/')[0].Trim().Split('.');
        if (parts.Length != 4)
        {
            return null;
        }
        var bytes = new byte[4];
        for (var i = 0; i < 4; i++)
        {
            var part = parts[i];
            var plain = part.Length is >= 1 and <= 3 && part.All(char.IsAsciiDigit) && (part.Length == 1 || part[0] != '0');
            if (!plain || !byte.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out bytes[i]))
            {
                return null;
            }
        }
        return new IPAddress(bytes);
    }
}
