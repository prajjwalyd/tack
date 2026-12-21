using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Tack.Core.Diagnostics;
using Tack.Core.Geometry;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Board.Hosting;

/// <summary>
/// The board's window: a plain popup over one monitor's work area, topmost,
/// never activated, kept out of Alt+Tab and the taskbar, aware of each
/// monitor's DPI, and with no redirection bitmap: its only content is the
/// compositor's. A window region the size of what the board draws makes the
/// rest of it see-through to the pointer, so clicks outside the board reach
/// the apps below and <see cref="PointerLeft"/> says the pointer left, with
/// no polling. UI thread only.
/// </summary>
sealed unsafe class BoardWindow : IDisposable
{
    const string ClassName = "TackCompositionBoard";

    static readonly Dictionary<nint, BoardWindow> s_windows = [];
    static bool s_registered;

    bool _tracking;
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
            fixed (char* name = ClassName)
            {
                hwnd = PInvoke.CreateWindowEx(
                    WINDOW_EX_STYLE.WS_EX_NOREDIRECTIONBITMAP | WINDOW_EX_STYLE.WS_EX_TOPMOST
                        | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE,
                    name, name, WINDOW_STYLE.WS_POPUP,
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
        Handle = (nint)hwnd.Value;
        s_windows[Handle] = this;
    }

    public nint Handle { get; }

    /// <summary>The pointer left the window's region (it had been over it).</summary>
    public event Action? PointerLeft;

    HWND Hwnd => (HWND)Handle;

    /// <summary>Shows the window over <paramref name="place"/>, topmost, without activating it.</summary>
    public void ShowAt(BoardPlace place)
    {
        PInvoke.SetWindowPos(Hwnd, HWND.HWND_TOPMOST, place.Position.X, place.Position.Y, place.Size.W, place.Size.H,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW);
        PInvoke.ShowWindow(Hwnd, SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE);
    }

    public void Hide() => PInvoke.ShowWindow(Hwnd, SHOW_WINDOW_CMD.SW_HIDE);

    /// <summary>Only <paramref name="area"/> (physical px, relative to the window) is the window's: drawn, and taking the pointer.</summary>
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

    void Moved()
    {
        if (_tracking)
        {
            return;
        }
        // One request per visit: Windows says once when the pointer leaves the region.
        var track = new TRACKMOUSEEVENT { cbSize = (uint)sizeof(TRACKMOUSEEVENT), dwFlags = TRACKMOUSEEVENT_FLAGS.TME_LEAVE, hwndTrack = Hwnd };
        _tracking = PInvoke.TrackMouseEvent(ref track);
    }

    void Left()
    {
        _tracking = false;
        PointerLeft?.Invoke();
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
                case PInvoke.WM_MOUSEMOVE when s_windows.TryGetValue((nint)hwnd.Value, out var window):
                    window.Moved();
                    return default;
                case PInvoke.WM_MOUSELEAVE when s_windows.TryGetValue((nint)hwnd.Value, out var window):
                    window.Left();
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
