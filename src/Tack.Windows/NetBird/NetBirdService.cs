using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.System.Services;

namespace Tack.Windows.NetBird;

/// <summary>
/// The NetBird service as Windows' Service Control Manager knows it: whether it
/// is installed and running, and, until disposed, a word each time it starts or
/// stops. Windows calls back on its thread pool when the service's status
/// changes (SubscribeServiceChangeNotifications), so no thread waits and
/// nothing wakes while the service stays as it is. It asks only what any
/// account may ask of a service.
/// </summary>
sealed unsafe class NetBirdService : IDisposable
{
    /// <summary>The service's name, as NetBird's installers register it.</summary>
    public const string Name = "netbird";

    readonly CloseServiceHandleSafeHandle _manager;
    readonly CloseServiceHandleSafeHandle? _service;
    GCHandle _self;
    PSC_NOTIFICATION_REGISTRATION _subscription;

    /// <summary>Opens the service named <paramref name="name"/>; <paramref name="watch"/> listens to its status too, if it is installed.</summary>
    NetBirdService(string name, bool watch)
    {
        _manager = PInvoke.OpenSCManager(null, null, PInvoke.SC_MANAGER_CONNECT);
        _service = _manager.IsInvalid ? null : PInvoke.OpenService(_manager, name, PInvoke.SERVICE_QUERY_STATUS);
        if (!Installed || !watch)
        {
            return;
        }
        _self = GCHandle.Alloc(this, GCHandleType.Weak);
        PSC_NOTIFICATION_REGISTRATION subscription;
        if (PInvoke.SubscribeServiceChangeNotifications(
            (SC_HANDLE)_service!.DangerousGetHandle(), SC_EVENT_TYPE.SC_EVENT_STATUS_CHANGE, &OnChange,
            (void*)GCHandle.ToIntPtr(_self), &subscription) == 0)
        {
            _subscription = subscription;
        }
    }

    /// <summary>
    /// The service started, stopped or is on its way to either. Raised on a
    /// thread-pool thread: a handler should do no more than wake someone, and
    /// must not throw.
    /// </summary>
    public event Action? Changed;

    /// <summary>NetBird is installed: its service is registered.</summary>
    public bool Installed => _service is { IsInvalid: false };

    /// <summary>The service says it is running.</summary>
    public bool Running
    {
        get
        {
            SERVICE_STATUS status;
            return Installed && PInvoke.QueryServiceStatus((SC_HANDLE)_service!.DangerousGetHandle(), &status)
                && status.dwCurrentState == SERVICE_STATUS_CURRENT_STATE.SERVICE_RUNNING;
        }
    }

    /// <summary>The service named <paramref name="name"/>, telling each change of its status until disposed.</summary>
    public static NetBirdService Watch(string name) => new(name, watch: true);

    /// <summary>Whether a service named <paramref name="name"/> is installed, asked once.</summary>
    public static bool IsInstalled(string name)
    {
        using var service = new NetBirdService(name, watch: false);
        return service.Installed;
    }

    /// <summary>Stops listening (waiting for a callback under way to return) and closes the handles.</summary>
    public void Dispose()
    {
        if (_subscription != default)
        {
            PInvoke.UnsubscribeServiceChangeNotifications(_subscription);
            _subscription = default;
        }
        if (_self.IsAllocated)
        {
            _self.Free();
        }
        _service?.Dispose();
        _manager.Dispose();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static void OnChange(uint notification, void* context)
    {
        if (GCHandle.FromIntPtr((nint)context).Target is NetBirdService service)
        {
            service.Changed?.Invoke();
        }
    }
}
