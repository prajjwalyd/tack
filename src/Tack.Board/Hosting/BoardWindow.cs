using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Tack.Core.Diagnostics;
using Tack.Core.Geometry;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Board.Hosting;

/// <summary>
/// The board's window: a plain popup over one monitor's work area, topmost,
/// never activated, kept out of Alt+Tab and the taskbar, aware of each
/// monitor's DPI, and with no redirection bitmap: its only content is the
/// compositor's, clipped by a window region to what the board draws (the
/// board and its shadow). It never takes the pointer, not even over the
/// board: layered and transparent to it, every click falls through to the
/// window under it. The board's input window, over it, takes the pointer
/// where the board does. UI thread only.
/// </summary>
sealed unsafe class BoardWindow : IDisposable
{
    const string ClassName = "TackCompositionBoard";

    /// <summary>What screen readers call the board's window, as the XAML board's; its input window, owned by it, holds the board's tree.</summary>
    const string Title = "Tack";

    static readonly Dictionary<nint, BoardWindow> s_windows = [];
    static bool s_registered;

    Rect? _region;

    public BoardWindow(BoardPlace place)
    {
        Register();
        var instance = PInvoke.GetModuleHandle((PCWSTR)null);
        // Per monitor whatever the host process declared, so the board is drawn at each monitor's own scale.
        var previous = PInvoke.SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        HWND hwnd;
        try
        {
            fixed (char* name = ClassName, title = Title)
            {
                hwnd = PInvoke.CreateWindowEx(
                    WINDOW_EX_STYLE.WS_EX_NOREDIRECTIONBITMAP | WINDOW_EX_STYLE.WS_EX_TOPMOST
                        | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE
                        | WINDOW_EX_STYLE.WS_EX_LAYERED | WINDOW_EX_STYLE.WS_EX_TRANSPARENT,
                    name, title, WINDOW_STYLE.WS_POPUP,
                    place.Position.X, place.Position.Y, place.Size.W, place.Size.H,
                    HWND.Null, HMENU.Null, instance, null);
            }
        }
        finally
        {
            PInvoke.SetThreadDpiAwarenessContext(previous);
        }
        if (hwnd.IsNull)
        {
            throw new Win32Exception();
        }
        // Layered only to be transparent to the pointer: fully opaque, the compositor's content shows as it is.
        PInvoke.SetLayeredWindowAttributes(hwnd, default, 255, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA);
        Handle = (nint)hwnd.Value;
        s_windows[Handle] = this;
    }

    public nint Handle { get; }

    HWND Hwnd => (HWND)Handle;

    /// <summary>Shows the window over <paramref name="place"/>, topmost, without activating it.</summary>
    public void ShowAt(BoardPlace place)
    {
        PInvoke.SetWindowPos(Hwnd, HWND.HWND_TOPMOST, place.Position.X, place.Position.Y, place.Size.W, place.Size.H,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW);
        PInvoke.ShowWindow(Hwnd, SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE);
    }

    public void Hide() => PInvoke.ShowWindow(Hwnd, SHOW_WINDOW_CMD.SW_HIDE);

    /// <summary>Only <paramref name="area"/> (physical px, relative to the window) is drawn.</summary>
    public void SetRegion(Rect area)
    {
        if (area == _region)
        {
            return;
        }
        _region = area;
        var region = PInvoke.CreateRectRgn(area.X, area.Y, area.X + area.W, area.Y + area.H);
        // The window owns the region from here on.
        PInvoke.SetWindowRgn(Hwnd, region, true);
    }

    public void Dispose()
    {
        if (s_windows.Remove(Handle))
        {
            PInvoke.DestroyWindow(Hwnd);
        }
    }

    static void Register()
    {
        if (s_registered)
        {
            return;
        }
        fixed (char* name = ClassName)
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WndProc,
                hInstance = PInvoke.GetModuleHandle((PCWSTR)null),
                hCursor = PInvoke.LoadCursor(HINSTANCE.Null, PInvoke.IDC_ARROW),
                lpszClassName = name,
            };
            if (PInvoke.RegisterClassEx(&windowClass) == 0)
            {
                throw new Win32Exception();
            }
        }
        s_registered = true;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static LRESULT WndProc(HWND hwnd, uint message, WPARAM wParam, LPARAM lParam)
    {
        try
        {
            switch (message)
            {
                case PInvoke.WM_MOUSEACTIVATE:
                    return (LRESULT)(nint)PInvoke.MA_NOACTIVATE;
                case PInvoke.WM_DPICHANGED:
                    // The board places its window itself, at each reveal, in the new monitor's pixels.
                    return default;
            }
        }
        catch (Exception e)
        {
            // An exception must never unwind into Windows: it would end the process.
            DevTrace.Write($"board window: message 0x{message:x} failed: {e}");
            return default;
        }
        return PInvoke.DefWindowProc(hwnd, message, wParam, lParam);
    }
}
