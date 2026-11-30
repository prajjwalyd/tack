using System.ComponentModel;
using System.Runtime.InteropServices;
using Tack.Core.Diagnostics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Power;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Edge;

/// <summary>
/// Hears, on the strips' thread, what can leave a strip lost while the board
/// sits tucked for hours: Windows may move a strip when the displays change, a
/// sleep or the lock screen may leave it out of place, and a topmost window
/// raised later sits over it. Another window coming to the front puts the
/// strips back on top, at once and again once it has settled; a display,
/// session or power change makes them again, once things have settled. Nothing
/// here polls: a hidden window that hears the broadcasts, the session and
/// display-state notifications, and an out-of-context foreground hook.
/// <para>
/// Not hooked: windows being shown. Every app's carets, tooltips and menus are
/// shown, so that hook wakes the thread many times a second, idle or not. A
/// topmost window shown over a strip without taking the focus is seen at the
/// next change of foreground instead.
/// </para>
/// </summary>
internal sealed unsafe class StripWatch : IDisposable
{
    public const string ClassName = "TackEdgeWatch";

    const nuint SettleTimer = 1;

    /// <summary>A display or power change comes in bursts; the strips are made once, after the last.</summary>
    const uint SettleMs = 500;

    const nuint RaiseTimer = 2;

    /// <summary>
    /// A window brought to the front may make itself topmost only after it is
    /// there (WinForms does): the strips go on top again this long after the last change.
    /// </summary>
    const uint RaiseMs = 250;

    const uint WtsSessionChange = 0x02B1;
    const uint PowerBroadcast = 0x0218;
    const uint ApmResumeSuspend = 7;
    const uint SkipOwnProcess = 2;

    static readonly uint s_taskbarCreated = PInvoke.RegisterWindowMessage("TaskbarCreated");

    [ThreadStatic]
    static StripWatch? t_current;

    readonly HWND _window;
    readonly HWINEVENTHOOK _foreground;
    readonly HPOWERNOTIFY _display;
    readonly Action _raise;
    readonly Action _remake;

    StripWatch(HWND window, HWINEVENTHOOK foreground, HPOWERNOTIFY display, Action raise, Action remake) =>
        (_window, _foreground, _display, _raise, _remake) = (window, foreground, display, raise, remake);

    /// <summary>
    /// Starts hearing, on the calling thread, which must pump messages: <paramref name="raise"/>
    /// when another window comes to the front, <paramref name="remake"/> when the strips
    /// must be made again. Throws a <see cref="Win32Exception"/> when its window cannot be made.
    /// </summary>
    public static StripWatch Start(HINSTANCE instance, Action raise, Action remake)
    {
        HWND window;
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
            // Top level, though never shown: only top-level windows hear
            // broadcasts (WM_DISPLAYCHANGE, resume, TaskbarCreated).
            window = PInvoke.CreateWindowEx(
                WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE, name, null, WINDOW_STYLE.WS_POPUP,
                0, 0, 0, 0, HWND.Null, HMENU.Null, instance, null);
            if (window.IsNull)
            {
                var error = new Win32Exception();
                PInvoke.UnregisterClass(name, instance);
                throw error;
            }
        }
        // Each is a help, not a must: without one, that change is not heard.
        if (!PInvoke.WTSRegisterSessionNotification(window, PInvoke.NOTIFY_FOR_THIS_SESSION))
        {
            DevTrace.Write($"edge watch: no session notifications ({Marshal.GetLastPInvokeError()})");
        }
        var guid = PInvoke.GUID_CONSOLE_DISPLAY_STATE;
        var display = PInvoke.RegisterPowerSettingNotification(
            (HANDLE)window.Value, &guid, REGISTER_NOTIFICATION_FLAGS.DEVICE_NOTIFY_WINDOW_HANDLE);
        var foreground = PInvoke.SetWinEventHook(
            PInvoke.EVENT_SYSTEM_FOREGROUND, PInvoke.EVENT_SYSTEM_FOREGROUND, HMODULE.Null, &OnForeground,
            0, 0, PInvoke.WINEVENT_OUTOFCONTEXT | SkipOwnProcess);
        var watch = new StripWatch(window, foreground, display, raise, remake);
        t_current = watch;
        return watch;
    }

    /// <summary>A strip heard the displays change: the same as this window hearing it.</summary>
    public void Changed(string why)
    {
        DevTrace.Write($"edge watch: {why}; the strips are made again once it settles");
        PInvoke.SetTimer(_window, SettleTimer, SettleMs, null);
    }

    public void Dispose()
    {
        t_current = null;
        if (!_foreground.IsNull)
        {
            PInvoke.UnhookWinEvent(_foreground);
        }
        if (!_display.IsNull)
        {
            PInvoke.UnregisterPowerSettingNotification(_display);
        }
        PInvoke.WTSUnRegisterSessionNotification(_window);
        var instance = (HINSTANCE)PInvoke.GetWindowLongPtr(_window, WINDOW_LONG_PTR_INDEX.GWLP_HINSTANCE);
        PInvoke.DestroyWindow(_window);
        fixed (char* name = ClassName)
        {
            PInvoke.UnregisterClass(name, instance);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    static void OnForeground(HWINEVENTHOOK hook, uint winEvent, HWND hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (t_current is { } watch)
        {
            Safely(watch._raise, "raising the strips");
            PInvoke.SetTimer(watch._window, RaiseTimer, RaiseMs, null);
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    static LRESULT WndProc(HWND hwnd, uint message, WPARAM wParam, LPARAM lParam)
    {
        if (t_current is { } watch && hwnd == watch._window && watch.Hear(message, wParam, lParam) is { } handled)
        {
            return handled;
        }
        return PInvoke.DefWindowProc(hwnd, message, wParam, lParam);
    }

    /// <summary>The message's answer, or null to let Windows answer it.</summary>
    LRESULT? Hear(uint message, WPARAM wParam, LPARAM lParam)
    {
        switch (message)
        {
            case PInvoke.WM_TIMER when wParam.Value == SettleTimer:
                PInvoke.KillTimer(_window, SettleTimer);
                Safely(_remake, "making the strips again");
                return default;
            case PInvoke.WM_TIMER when wParam.Value == RaiseTimer:
                PInvoke.KillTimer(_window, RaiseTimer);
                Safely(_raise, "raising the strips");
                return default;
            case PInvoke.WM_DISPLAYCHANGE:
                Changed("the displays changed");
                return default;
            case WtsSessionChange when wParam.Value is PInvoke.WTS_SESSION_UNLOCK or PInvoke.WTS_CONSOLE_CONNECT:
                Changed($"session change {wParam.Value}");
                return default;
            case PowerBroadcast:
                if (wParam.Value is PInvoke.PBT_APMRESUMEAUTOMATIC or ApmResumeSuspend)
                {
                    Changed("resumed");
                }
                else if (wParam.Value == PInvoke.PBT_POWERSETTINGCHANGE && DisplayOn(lParam))
                {
                    Changed("the display came on");
                }
                return (LRESULT)1;
            case var m when m == s_taskbarCreated:
                Changed("Explorer started again");
                return default;
        }
        return null;
    }

    /// <summary>Runs <paramref name="action"/>; an exception must never unwind into Windows.</summary>
    static void Safely(Action action, string what)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            DevTrace.Write($"edge watch: {what} failed: {e}");
        }
    }

    /// <summary>A console display state change, to on (1) or dimmed (2), not off (0).</summary>
    static bool DisplayOn(LPARAM lParam)
    {
        var setting = (POWERBROADCAST_SETTING*)lParam.Value;
        return setting != null && setting->PowerSetting == PInvoke.GUID_CONSOLE_DISPLAY_STATE
            && setting->DataLength >= sizeof(uint) && *(uint*)&setting->Data != 0;
    }
}
