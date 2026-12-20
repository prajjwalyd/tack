using Tack.Core.NetBird;
using Tack.Core.Phone;

namespace Tack.Windows.NetBird;

/// <summary>
/// NetBird on this PC, asked of its service through the service's own local
/// API (the DaemonService on its pipe, as NetBird's app and command-line tool
/// ask it), which needs no admin rights and no other program.
/// </summary>
public static class NetBirdDaemon
{
    /// <summary>A service that takes longer than this to answer one question is taken as not running.</summary>
    internal static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <summary>A StatusRequest asking for the full status (field 1, getFullPeerStatus, true), without probes.</summary>
    internal static readonly byte[] FullStatus = [0x08, 0x01];

    /// <summary>gRPC's status for a call this account may not make.</summary>
    internal const int PermissionDenied = 7;

    /// <summary>
    /// One look at NetBird now: the service's status, or why there is none.
    /// For an account that does not hold NetBird's connection the service
    /// answers without the full status, which says so. Continues on the thread pool.
    /// </summary>
    public static Task<NetBirdLook> LookAsync() => LookAsync(DaemonPipe.Name, NetBirdService.Name);

    internal static async Task<NetBirdLook> LookAsync(string pipe, string service)
    {
#if DEBUG
        if (DevNetBird.File is { } file)
        {
            return await DevNetBird.LookAsync(file).ConfigureAwait(false);
        }
#endif
        using var patience = new CancellationTokenSource(Patience);
        try
        {
            using var call = await DaemonCall.StartAsync(pipe, "Status", FullStatus, patience.Token).ConfigureAwait(false);
            if (call is not null && await call.NextAsync(patience.Token).ConfigureAwait(false) is { } message)
            {
                return NetBirdLook.Of(DaemonStatus.Read(message));
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or HttpRequestException or OperationCanceledException)
        {
        }
        return Unanswered(service);
    }

    /// <summary>What it means that the service did not answer: it is not running, or not even installed.</summary>
    internal static NetBirdLook Unanswered(string service) =>
        NetBirdService.IsInstalled(service) ? NetBirdLook.NotRunning : NetBirdLook.Missing;
}
