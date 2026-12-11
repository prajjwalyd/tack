using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Tack.Core.Diagnostics;
using Tack.Core.Edge;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Power;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Edge;

/// <summary>
/// Hears, on the strips' thread, what can leave a strip lost while the board
/// sits tucked for days (<see cref="EdgeNotice"/>): the displays changing, the
/// session coming back, the PC waking, the display coming back on, another
/// window coming to the front, and a full-screen app opening or closing. A
/// hidden top-level window of its own hears the broadcasts and notifications,
/// so they are heard even while there is no strip at all; an out-of-context
/// hook hears the foreground, and an appbar that asks for no room
/// (<see cref="FullScreenBar"/>, registered again when Explorer restarts) the
/// shell's word on full screen while edge reveal is on. Nothing here polls or waits on a timer.
/// </summary>
internal sealed unsafe class StripWatch : IDisposable
{
    public const string ClassName = "TackEdgeWatch";

    [ThreadStatic]
    static StripWatch? t_current;

    readonly HWND _window;
    readonly HINSTANCE _instance;
    readonly HWINEVENTHOOK _foreground;
    readonly HPOWERNOTIFY _display;
    readonly FullScreenBar _bar;

    StripWatch(HWND window, HINSTANCE instance)
    {
        (_window, _instance) = (window, instance);
        _bar = new FullScreenBar(window);
        t_current = this;
        // Each is a help, not a must: without one, only that change goes unheard.
        if (!PInvoke.WTSRegisterSessionNotification(window, PInvoke.NOTIFY_FOR_THIS_SESSION))
        {
            DevTrace.Write($"edge watch: no session notifications ({Marshal.GetLastPInvokeError()})");
        }
        var guid = PInvoke.GUID_CONSOLE_DISPLAY_STATE;
        _display = PInvoke.RegisterPowerSettingNotification(
            (HANDLE)window.Value, &guid, REGISTER_NOTIFICATION_FLAGS.DEVICE_NOTIFY_WINDOW_HANDLE);
        _foreground = PInvoke.SetWinEventHook(
            PInvoke.EVENT_SYSTEM_FOREGROUND, PInvoke.EVENT_SYSTEM_FOREGROUND, HMODULE.Null, &OnForeground,
            0, 0, PInvoke.WINEVENT_OUTOFCONTEXT | PInvoke.WINEVENT_SKIPOWNPROCESS);
    }

    /// <summary>
    /// Starts hearing on the strips' thread, which must pump messages; each
    /// notice goes to <see cref="StripThread.Heard"/> there. Throws a
    /// <see cref="Win32Exception"/> when its window cannot be made.
    /// </summary>
    public static StripWatch Start(HINSTANCE instance)
    {
        fixed (char* name = ClassName)
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WndProc,
                hInstance = instance,
                lpszClassName = name,
            };
            if (PInvoke.RegisterClassEx(&windowClass) == 0)
            {
                throw new Win32Exception();
            }
            // Top level, though never shown: only top-level windows hear broadcasts such as WM_DISPLAYCHANGE.
            var window = PInvoke.CreateWindowEx(
                WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE, name, null, WINDOW_STYLE.WS_POPUP,
                0, 0, 0, 0, HWND.Null, HMENU.Null, instance, null);
            if (window.IsNull)
            {
                var error = new Win32Exception();
                PInvoke.UnregisterClass(name, instance);
                throw error;
            }
            return new StripWatch(window, instance);
        }
    }

    /// <summary>Looks again once the message in hand is done: never from inside a strip's own message.</summary>
    public void Post(EdgeNotice notice) => PInvoke.PostMessage(_window, PInvoke.WM_APP, (nuint)notice, 0);

    /// <summary>The shell says when a full-screen app opens or closes (<see cref="FullScreenBar"/>), or no longer.</summary>
    public bool HearsFullScreen
    {
        get => _bar.On;
        set => _bar.On = value;
    }

    public void Dispose()
    {
        t_current = null;
        _bar.On = false;
        if (!_foreground.IsNull)
        {
            PInvoke.UnhookWinEvent(_foreground);
        }
        if (!_display.IsNull)
        {
            PInvoke.UnregisterPowerSettingNotification(_display);
        }
        PInvoke.WTSUnRegisterSessionNotification(_window);
        PInvoke.DestroyWindow(_window);
        fixed (char* name = ClassName)
        {
            PInvoke.UnregisterClass(name, _instance);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static void OnForeground(HWINEVENTHOOK hook, uint winEvent, HWND hwnd, int idObject, int idChild, uint thread, uint time) =>
        Tell(EdgeNotice.ForegroundChanged);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static LRESULT WndProc(HWND hwnd, uint message, WPARAM wParam, LPARAM lParam)
    {
        if (t_current is not { } watch || hwnd != watch._window)
        {
            return PInvoke.DefWindowProc(hwnd, message, wParam, lParam);
        }
        if (message == FullScreenBar.TaskbarCreated)
        {
            watch._bar.Renew();
        }
        else if (Notice(message, wParam, lParam) is { } notice)
        {
            Tell(notice);
        }
        // A power broadcast is answered TRUE; DefWindowProc does so.
        return PInvoke.DefWindowProc(hwnd, message, wParam, lParam);
    }

    /// <summary>What the message says, if it is one the strips care about.</summary>
    static EdgeNotice? Notice(uint message, WPARAM wParam, LPARAM lParam) => message switch
    {
        PInvoke.WM_APP => (EdgeNotice)wParam.Value,
        _ when FullScreenBar.Says(message, wParam) => EdgeNotice.FullScreenChanged,
        PInvoke.WM_DISPLAYCHANGE => EdgeNotice.DisplaysChanged,
        PInvoke.WM_WTSSESSION_CHANGE when wParam.Value is PInvoke.WTS_SESSION_UNLOCK or PInvoke.WTS_CONSOLE_CONNECT => EdgeNotice.SessionBack,
        PInvoke.WM_POWERBROADCAST when wParam.Value is PInvoke.PBT_APMRESUMEAUTOMATIC or PInvoke.PBT_APMRESUMESUSPEND => EdgeNotice.Resumed,
        PInvoke.WM_POWERBROADCAST when wParam.Value == PInvoke.PBT_POWERSETTINGCHANGE && DisplayOn(lParam) => EdgeNotice.DisplayOn,
        _ => null,
    };

    /// <summary>The console display's state changed to on (1) or dimmed (2), not off (0).</summary>
    static bool DisplayOn(LPARAM lParam)
    {
        var setting = (POWERBROADCAST_SETTING*)lParam.Value;
        return setting != null && setting->PowerSetting == PInvoke.GUID_CONSOLE_DISPLAY_STATE
            && setting->DataLength >= sizeof(uint) && *(uint*)&setting->Data != 0;
    }

    /// <summary>Hands the notice on; an exception must never unwind into Windows.</summary>
    static void Tell(EdgeNotice notice)
    {
        try
        {
            StripThread.Current?.Heard(notice);
        }
        catch (Exception e)
        {
            DevTrace.Write($"edge watch: {notice} failed: {e}");
        }
    }
}
