using Windows.Win32;
using Windows.Win32.System.Services;

namespace Tack.Windows.NetBird;

/// <summary>
/// The NetBird service as Windows' Service Control Manager knows it: whether it
/// is installed and running, asked once each time. It asks only what any
/// account may ask of a service. <see cref="ServiceWatch"/> hears it start and stop.
/// </summary>
static unsafe class NetBirdService
{
    /// <summary>The service's name, as NetBird's installers register it.</summary>
    public const string Name = "netbird";

    /// <summary>Whether a service named <paramref name="name"/> is installed.</summary>
    public static bool IsInstalled(string name) => Ask(name, _ => true);

    /// <summary>Whether the service named <paramref name="name"/> says it is running.</summary>
    public static bool IsRunning(string name) => Ask(name, service =>
    {
        SERVICE_STATUS status;
        return PInvoke.QueryServiceStatus(service, &status) && status.dwCurrentState == SERVICE_STATUS_CURRENT_STATE.SERVICE_RUNNING;
    });

    /// <summary>Opens the service named <paramref name="name"/> to ask it <paramref name="question"/>; false if it is not installed.</summary>
    static bool Ask(string name, Func<SC_HANDLE, bool> question)
    {
        using var manager = PInvoke.OpenSCManager(null, null, PInvoke.SC_MANAGER_CONNECT);
        if (manager.IsInvalid)
        {
            return false;
        }
        using var service = PInvoke.OpenService(manager, name, PInvoke.SERVICE_QUERY_STATUS);
        return !service.IsInvalid && question((SC_HANDLE)service.DangerousGetHandle());
    }
}
