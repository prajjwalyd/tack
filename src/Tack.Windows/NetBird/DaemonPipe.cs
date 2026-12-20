using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Tack.Windows.NetBird;

/// <summary>
/// Opens the NetBird service's pipe as NetBird's own clients do
/// (client/internal/daemonaddr): first the name under
/// ProtectedPrefix\Administrators, where only an administrator or LocalSystem
/// can make a pipe, so the name vouches for it; then the plain name, kept only
/// when LocalSystem, the Administrators or this user made it (a NetBird run by
/// the user itself). It asks to read and to write data and no more (NetBird
/// 0.85 refuses GENERIC_WRITE), and lets the service identify Tack, not act as it.
/// </summary>
static class DaemonPipe
{
    /// <summary>The pipe's name in NetBird's default address, npipe://netbird.</summary>
    public const string Name = "netbird";

    const string Protected = @"ProtectedPrefix\Administrators\";

    /// <summary>The pipe, open; null when no trusted NetBird answers under <paramref name="name"/>.</summary>
    public static NamedPipeClientStream? Open(string name)
    {
        foreach (var path in (ReadOnlySpan<string>)[Protected + name, name])
        {
            var pipe = new NamedPipeClientStream(
                ".", path, PipeAccessRights.Read | PipeAccessRights.WriteData, PipeOptions.Asynchronous,
                TokenImpersonationLevel.Identification, HandleInheritability.None);
            try
            {
                // Once, without waiting: a missing pipe is a service that is not running.
                pipe.Connect(0);
                if (path.StartsWith(Protected, StringComparison.Ordinal) || Trusted(pipe))
                {
                    return pipe;
                }
            }
            catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException)
            {
            }
            pipe.Dispose();
        }
        return null;
    }

    /// <summary>Whether LocalSystem, the Administrators or this user made the pipe.</summary>
    static bool Trusted(NamedPipeClientStream pipe)
    {
        var owner = pipe.GetAccessControl().GetOwner(typeof(SecurityIdentifier));
        using var me = WindowsIdentity.GetCurrent();
        return owner is SecurityIdentifier sid
            && (sid.IsWellKnown(WellKnownSidType.LocalSystemSid)
                || sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid)
                || sid == me.User);
    }
}
