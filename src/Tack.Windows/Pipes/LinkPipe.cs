using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Tack.Windows.Pipes;

/// <summary>
/// The named pipe between Tack and Settings, both ends. Its name is the
/// identity's link name (<see cref="Core.AppIdentity.LinkName"/>) and the
/// user's SID: pipe names are shared by every session on the PC, and another
/// user's Tack must neither collide with this one nor reach it. Only this user
/// may open it, Tack creates it first or not at all, and Settings checks
/// that the pipe it reached belongs to this user.
/// </summary>
public static class LinkPipe
{
    static readonly SecurityIdentifier s_user = WindowsIdentity.GetCurrent().User
        ?? throw new InvalidOperationException("This process has no user SID.");

    /// <summary>The pipe's full name for <paramref name="linkName"/>, as "app.tack.board.link.S-1-5-21-…".</summary>
    public static string FullName(string linkName) => $"{linkName}.{s_user.Value}";

    /// <summary>
    /// Tack's end: one client at a time, asynchronous, readable and writable by
    /// this user alone. Throws if the name is taken, by another Tack or by
    /// anything else that got there first (FirstPipeInstance), rather than
    /// share a pipe with it.
    /// </summary>
    /// <exception cref="IOException">The pipe already exists.</exception>
    /// <exception cref="UnauthorizedAccessException">The pipe already exists and is not this user's.</exception>
    public static NamedPipeServerStream Serve(string linkName)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var security = new PipeSecurity();
        security.AddAccessRule(new PipeAccessRule(s_user, PipeAccessRights.ReadWrite, AccessControlType.Allow));
        // The owner Settings' CurrentUserOnly compares with its own, as .NET's own CurrentUserOnly server sets it.
        if (identity.Owner is { } owner)
        {
            security.SetOwner(owner);
        }
        return NamedPipeServerStreamAcl.Create(
            FullName(linkName),
            PipeDirection.InOut,
            maxNumberOfServerInstances: 1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance,
            inBufferSize: 0,
            outBufferSize: 0,
            security);
    }

    /// <summary>
    /// Settings' end, connected to Tack's; null if no Tack answered within
    /// <paramref name="wait"/>. CurrentUserOnly refuses a pipe another user made.
    /// </summary>
    public static async Task<NamedPipeClientStream?> ConnectAsync(string linkName, TimeSpan wait, CancellationToken cancel = default)
    {
        var pipe = new NamedPipeClientStream(
            ".", FullName(linkName), PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await pipe.ConnectAsync(wait, cancel).ConfigureAwait(false);
            return pipe;
        }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            return null;
        }
    }
}
