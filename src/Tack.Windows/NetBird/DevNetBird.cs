#if DEBUG
using System.Text.Json;
using Tack.Core.NetBird;
using Tack.Core.Phone;
using Tack.Core.Storage;

namespace Tack.Windows.NetBird;

/// <summary>
/// Development builds only: TACK_DEBUG_NETBIRD=&lt;file&gt; makes a Tack run
/// with TACK_HOME take NetBird's status from that file, as
/// <c>netbird status --json</c> writes it, instead of asking NetBird. The
/// phone board is then served on the file's address (a loopback one, say) to
/// the peers it lists, so it can be tried with clients on this PC without
/// reaching the real network. The file is read once per look. A release build
/// has no such switch: only NetBird's own service names the peers.
/// </summary>
static class DevNetBird
{
    /// <summary>The file to read, or null to ask NetBird.</summary>
    public static string? File =>
        Environment.GetEnvironmentVariable(TackPaths.HomeVariable) is { Length: > 0 }
        && Environment.GetEnvironmentVariable("TACK_DEBUG_NETBIRD") is { Length: > 0 } file
            ? file
            : null;

    /// <summary>What the file says: connected when it gives this PC an address and name, disconnected otherwise.</summary>
    public static async Task<NetBirdLook> LookAsync(string file)
    {
        try
        {
            using var json = JsonDocument.Parse(await System.IO.File.ReadAllBytesAsync(file).ConfigureAwait(false));
            var root = json.RootElement;
            var peers = new List<Peer>();
            if (root.TryGetProperty("peers", out var list) && list.TryGetProperty("details", out var details))
            {
                foreach (var peer in details.EnumerateArray())
                {
                    if (NetBirdStatus.ParseIpv4(Text(peer, "netbirdIp")) is { } ip && Text(peer, "publicKey") is { Length: > 0 } key)
                    {
                        peers.Add(new Peer(ip, Text(peer, "fqdn").TrimEnd('.'), key));
                    }
                }
            }
            var fqdn = Text(root, "fqdn").TrimEnd('.');
            // Any address, loopback included: this file stands in for NetBird on one PC.
            if (NetBirdStatus.ParseIpv4(Text(root, "netbirdIp")) is { } me && fqdn.Length > 0)
            {
                return NetBirdLook.Connected(new NetBirdStatus(me, fqdn, peers));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
        }
        return new NetBirdLook(NetBirdState.Disconnected, null);
    }

    static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;
}
#endif
