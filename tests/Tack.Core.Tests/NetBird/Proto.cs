using System.Text;

namespace Tack.Core.Tests.NetBird;

/// <summary>
/// Writes protobuf messages for tests, as NetBird's service sends them: the
/// StatusResponse fields Tack reads, by their numbers in NetBird's
/// client/proto/daemon.proto, and others Tack must step over.
/// </summary>
static class Proto
{
    /// <summary>A text, bytes or message field.</summary>
    public static byte[] Field(int number, byte[] value) => [.. Varint((ulong)number << 3 | 2), .. Varint((ulong)value.Length), .. value];

    public static byte[] Field(int number, string text) => Field(number, Encoding.UTF8.GetBytes(text));

    /// <summary>A number field (wire type 0), as a bool or an int is sent.</summary>
    public static byte[] Number(int number, ulong value) => [.. Varint((ulong)number << 3), .. Varint(value)];

    /// <summary>A fixed 64-bit field (wire type 1), as a double is sent.</summary>
    public static byte[] Fixed64(int number) => [.. Varint((ulong)number << 3 | 1), 1, 2, 3, 4, 5, 6, 7, 8];

    /// <summary>A fixed 32-bit field (wire type 5), as a float is sent.</summary>
    public static byte[] Fixed32(int number) => [.. Varint((ulong)number << 3 | 5), 1, 2, 3, 4];

    /// <summary>A StatusResponse: the state (field 1) and, if given, the full status (field 2).</summary>
    public static byte[] Status(string state, byte[]? full = null) =>
        [.. Field(1, state), .. full is null ? Array.Empty<byte>() : Field(2, full), .. Field(3, "0.85.2")];

    /// <summary>A FullStatus: this PC (field 3) and the peers (field 4), with a management state (field 1) before them.</summary>
    public static byte[] Full(string ip, string fqdn, params byte[][] peers) =>
        [.. Field(1, [.. Field(1, "https://example.test:443"), .. Number(2, 1)]),
            .. Field(3, [.. Field(1, ip), .. Field(2, "bXlwYw=="), .. Number(3, 1), .. Field(4, fqdn), .. Number(9, 51820)]),
            .. peers.SelectMany(p => Field(4, p))];

    /// <summary>A PeerState: address (1), key (2), connection (3), when that changed (4, a message), name (9).</summary>
    public static byte[] Peer(string ip, string key, string fqdn, string connection = "Idle") =>
        [.. Field(1, ip), .. Field(2, key), .. Field(3, connection), .. Field(4, [.. Number(1, 1734000000), .. Number(2, 5)]),
            .. Number(5, 1), .. Field(9, fqdn), .. Number(13, 1024)];

    static byte[] Varint(ulong value)
    {
        var bytes = new List<byte>();
        do
        {
            var b = (byte)(value & 0x7f);
            value >>= 7;
            bytes.Add(value == 0 ? b : (byte)(b | 0x80));
        }
        while (value != 0);
        return [.. bytes];
    }
}
