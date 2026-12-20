using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Input;

/// <summary>Where the pointer is and what is under it, read straight from Windows.</summary>
public static unsafe class Pointer
{
    static readonly string[] s_taskbarClasses =
        ["Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland"];

    /// <summary>
    /// Where the pointer is, in physical pixels; null when Windows will not say
    /// (the lock screen or a UAC prompt: another desktop has the input).
    /// </summary>
    public static (int X, int Y)? Position()
    {
        System.Drawing.Point point;
        return PInvoke.GetPhysicalCursorPos(&point) ? (point.X, point.Y) : null;
    }

    /// <summary>The key or mouse button is held right now.</summary>
    internal static bool KeyDown(VIRTUAL_KEY key) => (PInvoke.GetAsyncKeyState((int)key) & 0x8000) != 0;

    /// <summary>The left or right mouse button is held right now.</summary>
    public static bool ButtonHeld() => KeyDown(VIRTUAL_KEY.VK_LBUTTON) || KeyDown(VIRTUAL_KEY.VK_RBUTTON);

    /// <summary>Esc is held right now, whichever window has the keyboard: a drag gives up on it, as OLE's does.</summary>
    public static bool EscapeHeld() => KeyDown(VIRTUAL_KEY.VK_ESCAPE);

    /// <summary>
    /// A mouse button is held right now, off the taskbar: a window coming to
    /// the front now was brought there by a click elsewhere. One on the
    /// taskbar is not that: a click on the tray icon toggles the board itself
    /// when the button comes up, and tucking on the way down would make it
    /// bounce straight back. WindowFromPoint may send the window under the
    /// pointer a message and wait for its answer: never under a lock.
    /// </summary>
    public static bool ClickingOffTaskbar() => ButtonHeld() && Position() is { } at && !OnTaskbar(at.X, at.Y);

    /// <summary>A window of this process (the board's, its menu) is under the point, not another app's: Settings, a process of its own, counts as another app's.</summary>
    public static bool OnOwnWindow(int x, int y)
    {
        var hwnd = PInvoke.WindowFromPoint(new System.Drawing.Point(x, y));
        uint process = 0;
        return !hwnd.IsNull && PInvoke.GetWindowThreadProcessId(hwnd, &process) != 0 && process == (uint)Environment.ProcessId;
    }

    /// <summary>The taskbar (on any monitor) or the notification area's overflow is under the point.</summary>
    public static bool OnTaskbar(int x, int y)
    {
        var hwnd = PInvoke.WindowFromPoint(new System.Drawing.Point(x, y));
        if (hwnd.IsNull)
        {
            return false;
        }
        var root = PInvoke.GetAncestor(hwnd, GET_ANCESTOR_FLAGS.GA_ROOT);
        Span<char> name = stackalloc char[64];
        int length;
        fixed (char* buffer = name)
        {
            length = PInvoke.GetClassName(root, buffer, name.Length);
        }
        return length > 0 && s_taskbarClasses.Contains(name[..length].ToString());
    }
}
