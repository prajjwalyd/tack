using Tack.Core.NetBird;

namespace Tack.Core.Phone;

/// <summary>NetBird on this PC as one look found it: in the phone card's words, and this PC's status while it has an address.</summary>
/// <param name="Status">This PC on the network and its peers; null unless <paramref name="State"/> is Connected or Alone.</param>
public sealed record NetBirdLook(NetBirdState State, NetBirdStatus? Status)
{
    public static readonly NetBirdLook Missing = new(NetBirdState.Missing, null);

    public static readonly NetBirdLook NotRunning = new(NetBirdState.NotRunning, null);

    /// <summary>Whether <paramref name="other"/> says the same: the state, and the same status or none.</summary>
    public bool Same(NetBirdLook? other) =>
        other is not null && State == other.State && (Status is null ? other.Status is null : Status.Same(other.Status));

    /// <summary>Connected with <paramref name="status"/>: alone while NetBird gives it no peers.</summary>
    public static NetBirdLook Connected(NetBirdStatus status) =>
        new(status.Peers.Count == 0 ? NetBirdState.Alone : NetBirdState.Connected, status);

    /// <summary>
    /// What a status from NetBird's service means. An address is what counts:
    /// while NetBird gives this PC one, the board can be served there, whatever
    /// the service's word, which can lag behind it. Without one, the word says
    /// why, and a Connected without the full status means another Windows
    /// account holds the connection.
    /// </summary>
    public static NetBirdLook Of(DaemonStatus daemon) => daemon switch
    {
        { Status: { } status } => Connected(status),
        { State: "NeedsLogin" or "LoginFailed" or "SessionExpired" } => new(NetBirdState.SignIn, null),
        { State: "Connected", Detailed: false } => new(NetBirdState.OtherAccount, null),
        _ => new(NetBirdState.Disconnected, null),
    };
}
