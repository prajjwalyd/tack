using System.Net;
using Tack.Core.NetBird;

namespace Tack.Core.Phone.Serving;

/// <summary>
/// NetBird's peers as the phone server knows them: the status it started with,
/// replaced by each newer one NetBird sends, so it is as fresh as NetBird's
/// own. A status that puts this PC at another address is ignored: the server
/// is restarted for that. Safe on any thread.
/// </summary>
/// <param name="status">This PC's status when the server started.</param>
public sealed class PeerBook(NetBirdStatus status)
{
    NetBirdStatus _status = status;

    /// <summary>The status as last told.</summary>
    public NetBirdStatus Status => Volatile.Read(ref _status);

    /// <summary>The peer at <paramref name="ip"/> with this PC's status, if NetBird lists one there.</summary>
    public PeerMatch? Find(IPAddress ip) => Status is var now && now.PeerAt(ip) is { } peer ? new PeerMatch(now, peer) : null;

    /// <summary>A newer status, from one caller at a time; ignored if it puts this PC at another address.</summary>
    public void Update(NetBirdStatus status)
    {
        if (status.Ip.Equals(Status.Ip))
        {
            Volatile.Write(ref _status, status);
        }
    }
}
