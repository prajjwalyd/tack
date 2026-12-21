#if DEBUG
using Tack.Core.NetBird;
using Tack.Core.Storage;

namespace Tack.Windows.NetBird;

/// <summary>
/// Development builds only: TACK_DEBUG_NETBIRD=&lt;file&gt; makes a Tack run
/// with TACK_HOME read NetBird's status from that file, as
/// <c>netbird status --json</c> writes it, instead of asking NetBird. The
/// phone board is then served on the file's address (a loopback one, say) to
/// the peers it lists, so it can be tried with clients on this PC without
/// reaching the real network. A release build has no such switch: only
/// NetBird's own tool names the peers.
/// </summary>
static class DevNetBird
{
    /// <summary>The file to read, or null to ask NetBird.</summary>
    public static string? File =>
        Environment.GetEnvironmentVariable(TackPaths.HomeVariable) is { Length: > 0 }
        && Environment.GetEnvironmentVariable("TACK_DEBUG_NETBIRD") is { Length: > 0 } file
            ? file
            : null;

    /// <summary>The status the file gives; null when it cannot be read, as when NetBird is not connected.</summary>
    public static async Task<NetBirdStatus?> StatusAsync(string file)
    {
        try
        {
            return NetBirdStatus.Parse(await System.IO.File.ReadAllTextAsync(file).ConfigureAwait(false));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
#endif
