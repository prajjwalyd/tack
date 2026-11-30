using System.ComponentModel;
using System.Runtime.InteropServices;
using Tack.Core.Geometry;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Ole;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Windows.Edge;

/// <summary>
/// One strip: its window, the zone it was made for, and where it came out.
/// Windows can move, hide or re-order a window behind its owner's back (a
/// display change, a sleep), so the window itself is checked, not only the
/// zone remembered for it.
/// </summary>
/// <param name="Window">The strip window.</param>
/// <param name="Zone">The zone it was made for, physical px.</param>
/// <param name="Placed">Where it came out once made, which a monitor of another DPI may round.</param>
internal readonly unsafe record struct StripWindow(HWND Window, Rect Zone, RECT Placed)
{
    /// <summary>The window as it was made: still there, shown, topmost and where it was put.</summary>
    public bool Intact()
    {
        RECT rect;
        return PInvoke.IsWindow(Window) && PInvoke.IsWindowVisible(Window)
            && ExStyle.Has(Window, WINDOW_EX_STYLE.WS_EX_TOPMOST)
            && PInvoke.GetWindowRect(Window, &rect)
            && rect.left == Placed.left && rect.top == Placed.top && rect.right == Placed.right && rect.bottom == Placed.bottom;
    }

    /// <summary>Makes a strip over <paramref name="zone"/>, of the class <see cref="StripThread.ClassName"/>, dropped on through <paramref name="dropTarget"/>.</summary>
    public static StripWindow Make(Rect zone, HINSTANCE instance, void* dropTarget)
    {
        // Never activated, and not in Alt+Tab or the taskbar. Layered with a
        // constant alpha of 1: all but invisible, yet still hit-tested.
        const WINDOW_EX_STYLE Style = WINDOW_EX_STYLE.WS_EX_TOPMOST | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW
            | WINDOW_EX_STYLE.WS_EX_NOACTIVATE | WINDOW_EX_STYLE.WS_EX_LAYERED;
        HWND hwnd;
        fixed (char* name = StripThread.ClassName)
        {
            hwnd = PInvoke.CreateWindowEx(
                Style, name, null, WINDOW_STYLE.WS_POPUP, zone.X, zone.Y, zone.W, zone.H,
                HWND.Null, HMENU.Null, instance, null);
        }
        if (hwnd.IsNull)
        {
            throw new Win32Exception();
        }
        try
        {
            if (!PInvoke.SetLayeredWindowAttributes(hwnd, default, 1, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA))
            {
                throw new Win32Exception();
            }
            Marshal.ThrowExceptionForHR(PInvoke.RegisterDragDrop(hwnd, (IDropTarget*)dropTarget).Value);
            // Again, in physical px: a window made on a monitor of another DPI
            // may not come out where it was asked.
            if (!PInvoke.SetWindowPos(
                hwnd, HWND.HWND_TOPMOST, zone.X, zone.Y, zone.W, zone.H,
                SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW))
            {
                throw new Win32Exception();
            }
        }
        catch (ExternalException)
        {
            PInvoke.RevokeDragDrop(hwnd);
            PInvoke.DestroyWindow(hwnd);
            throw;
        }
        RECT placed;
        PInvoke.GetWindowRect(hwnd, &placed);
        return new StripWindow(hwnd, zone, placed);
    }

    /// <summary>The pointer is on it now.</summary>
    public bool HasPointer() => StripPointer.IsInside(Window);

    /// <summary>
    /// Puts the strip back above every other topmost window, where a window
    /// raised since may have covered it. Not moved, sized or activated.
    /// </summary>
    public void Raise() => PInvoke.SetWindowPos(
        Window, HWND.HWND_TOPMOST, 0, 0, 0, 0,
        SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE
        | SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOOWNERZORDER);
}
