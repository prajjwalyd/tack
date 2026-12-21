using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Tack.Core.Diagnostics;
using Tack.Core.Threading;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Services;

namespace Tack.Windows.NetBird;

/// <summary>
/// A word each time a service starts or stops, until disposed, from
/// NotifyServiceStatusChange. Windows delivers each answer as an APC to the
/// thread that asked, which hears it only in an alertable wait: the UI
/// thread, which sleeps in one anyway (<c>MessageLoop</c>), so the watch takes
/// no thread of its own and nothing wakes while the service stays as it is.
/// The APC only notes the answer: asking for the next is an RPC, which is not
/// safe inside it, so that is posted to the same thread. Made and disposed on
/// any thread; everything native happens on the loop's.
/// </summary>
sealed unsafe class ServiceWatch : IDisposable
{
    /// <summary>Every state a service can be in, so the first answer comes at once, with the state as it is.</summary>
    const SERVICE_NOTIFY AnyState = SERVICE_NOTIFY.SERVICE_NOTIFY_STOPPED | SERVICE_NOTIFY.SERVICE_NOTIFY_START_PENDING
        | SERVICE_NOTIFY.SERVICE_NOTIFY_STOP_PENDING | SERVICE_NOTIFY.SERVICE_NOTIFY_RUNNING | SERVICE_NOTIFY.SERVICE_NOTIFY_CONTINUE_PENDING
        | SERVICE_NOTIFY.SERVICE_NOTIFY_PAUSE_PENDING | SERVICE_NOTIFY.SERVICE_NOTIFY_PAUSED;

    readonly string _name;
    readonly IUiQueue _loop;
    readonly Action _changed;
    readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Where Windows writes an answer: native, as it must stay put until the answer comes or the handle closes.</summary>
    readonly SERVICE_NOTIFY_2W* _notify = (SERVICE_NOTIFY_2W*)NativeMemory.AllocZeroed((nuint)sizeof(SERVICE_NOTIFY_2W));
    GCHandle _self;
    CloseServiceHandleSafeHandle? _manager;
    CloseServiceHandleSafeHandle? _service;

    /// <summary>The state the last answer gave; null until the first, which tells what is, not a change.</summary>
    SERVICE_STATUS_CURRENT_STATE? _state;
    bool _closed;

    ServiceWatch(string name, IUiQueue loop, Action changed) => (_name, _loop, _changed) = (name, loop, changed);

    /// <summary>
    /// Watches the service named <paramref name="name"/> from <paramref name="loop"/>'s
    /// thread, which must wait alertably, calling <paramref name="changed"/>
    /// there each time it starts or stops (or is on its way to either).
    /// </summary>
    public static ServiceWatch Start(string name, IUiQueue loop, Action changed)
    {
        var watch = new ServiceWatch(name, loop, changed);
        if (!loop.Post(watch.Open))
        {
            watch._ready.TrySetResult();
        }
        return watch;
    }

    /// <summary>The first question is asked (or the service is not there to ask): a change from here on is heard.</summary>
    public Task Ready => _ready.Task;

    /// <summary>Stops listening, on the loop's thread. A loop already gone ends the process, and the watch with it.</summary>
    public void Dispose() => _loop.Post(Close);

    void Open()
    {
        if (!_closed)
        {
            _self = GCHandle.Alloc(this);
            Connect();
            Ask(again: true);
        }
        _ready.TrySetResult();
    }

    void Connect()
    {
        _manager = PInvoke.OpenSCManager(null, null, PInvoke.SC_MANAGER_CONNECT);
        _service = _manager.IsInvalid ? null : PInvoke.OpenService(_manager, _name, PInvoke.SERVICE_QUERY_STATUS);
    }

    /// <summary>Asks for the next answer; once lagging too far behind (<paramref name="again"/>), with new handles, as the documentation says.</summary>
    void Ask(bool again)
    {
        if (_closed || _service is not { IsInvalid: false } service)
        {
            return;
        }
        *_notify = new SERVICE_NOTIFY_2W
        {
            dwVersion = PInvoke.SERVICE_NOTIFY_STATUS_CHANGE,
            pfnNotifyCallback = &OnAnswer,
            pContext = (void*)GCHandle.ToIntPtr(_self),
        };
        var error = (WIN32_ERROR)PInvoke.NotifyServiceStatusChange(service, AnyState, _notify);
        if (error == WIN32_ERROR.ERROR_SERVICE_NOTIFY_CLIENT_LAGGING && again)
        {
            Disconnect();
            Connect();
            Ask(again: false);
        }
        else if (error != WIN32_ERROR.ERROR_SUCCESS)
        {
            // Marked for deletion (NetBird being uninstalled), or failed: the handle goes, and the follow looks once more.
            DevTrace.Write($"netbird: the service watch stopped: {error}");
            Disconnect();
            _changed();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static void OnAnswer(void* parameter)
    {
        var notify = (SERVICE_NOTIFY_2W*)parameter;
        if (GCHandle.FromIntPtr((nint)notify->pContext).Target is ServiceWatch watch && !watch._closed)
        {
            watch.Heard(notify->dwNotificationStatus, notify->ServiceStatus.dwCurrentState);
        }
    }

    void Heard(uint status, SERVICE_STATUS_CURRENT_STATE state)
    {
        if (status != 0)
        {
            DevTrace.Write($"netbird: the service watch stopped: {(WIN32_ERROR)status}");
            _changed();
            return;
        }
        var changed = _state is { } last && last != state;
        _state = state;
        _loop.Post(() => Ask(again: true));
        if (changed)
        {
            _changed();
        }
    }

    void Disconnect()
    {
        _service?.Dispose();
        _manager?.Dispose();
        (_service, _manager) = (null, null);
    }

    void Close()
    {
        _closed = true;
        Disconnect();
        // No answer is queued once the handle is closed; one queued before runs now, while its buffer is still here.
        PInvoke.SleepEx(0, true);
        NativeMemory.Free(_notify);
        if (_self.IsAllocated)
        {
            _self.Free();
        }
    }
}
