using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Tack.Board.Input;
using Tack.Core.Diagnostics;
using Tack.Core.Geometry;
using Tack.Core.Pinboard.Input;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.Input;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Board.Hosting;

/// <summary>
/// Where the board takes the pointer, the keyboard and screen readers: an
/// empty window exactly over the board's drawing window (owned by it, so
/// always just above it), which draws nothing and whose region is only the
/// board and its lift margin, and fresh from the edge the way from there to
/// the board until the pointer reaches it. Clicks anywhere else, the board's
/// shadow included, reach the apps below, and Windows says once when the
/// pointer leaves (<c>WM_MOUSELEAVE</c>), with no polling; the board says when
/// the pointer reaches it, so the app knows it was visited. A press on the way
/// from the edge only tucks the board, as a click elsewhere would. It is never activated by a
/// click; it takes the keyboard only when the app makes it the foreground
/// window (the show-or-hide shortcut). UI Automation asks it for the board's
/// tree. Drops are taken here too. UI thread only.
/// </summary>
sealed unsafe class InputWindow : IDisposable
{
    const string ClassName = "TackBoardInput";

    /// <summary>No title: screen readers see a nameless pane holding the board, as in the XAML board's window, under the drawing window's "Tack".</summary>
    const string Title = "";

    /// <summary>MK_CONTROL in a wheel message's keys.</summary>
    const nuint ControlKey = 0x0008;

    static readonly Dictionary<nint, InputWindow> s_windows = [];
    static bool s_registered;

    readonly IBoardPointer _pointer;
    readonly WindowInput _input;
    readonly InputRegion _region;
    bool _tracking;

    /// <summary>The pointer is on the board itself (or the tip), not only on its way there.</summary>
    bool _onBoard;

    public InputWindow(nint owner, BoardPlace place, WindowInput input)
    {
        (_input, _pointer) = (input, input.Pointer);
        Register();
        var previous = PInvoke.SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        HWND hwnd;
        try
        {
            fixed (char* name = ClassName, title = Title)
            {
                hwnd = PInvoke.CreateWindowEx(
                    WINDOW_EX_STYLE.WS_EX_NOREDIRECTIONBITMAP | WINDOW_EX_STYLE.WS_EX_TOPMOST
                        | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE,
                    name, title, WINDOW_STYLE.WS_POPUP,
                    place.Position.X, place.Position.Y, place.Size.W, place.Size.H,
                    (HWND)owner, HMENU.Null, PInvoke.GetModuleHandle((PCWSTR)null), null);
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
        _region = new InputRegion(Handle);
        _region.Apply();
    }

    public nint Handle { get; }

    HWND Hwnd => (HWND)Handle;

    /// <summary>
    /// Shows it over <paramref name="place"/>, topmost, without activating it,
    /// taking the pointer on the way from the edge too if the place has one.
    /// </summary>
    public void ShowAt(BoardPlace place)
    {
        _region.Approach(place.Approach);
        PInvoke.SetWindowPos(Hwnd, HWND.HWND_TOPMOST, place.Position.X, place.Position.Y, place.Size.W, place.Size.H,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW);
    }

    public void Hide()
    {
        PInvoke.ShowWindow(Hwnd, SHOW_WINDOW_CMD.SW_HIDE);
        (_tracking, _onBoard) = (false, false);
    }

    /// <summary>Only <paramref name="area"/> (physical px, relative to the window), and <paramref name="also"/> if given, take the pointer, with the way from the edge while that lasts.</summary>
    public void SetRegion(Rect area, Rect? also = null) => _region.Set(area, also);

    /// <summary>Whether the pointer is over the part of the board that takes it now.</summary>
    public bool HasPointer() => PInvoke.GetCursorPos(out var at) && PInvoke.WindowFromPoint(at) == Hwnd;

    /// <summary>Keeps the pointer for a press until <see cref="Release"/>, wherever it goes.</summary>
    public void Capture() => PInvoke.SetCapture(Hwnd);

    public void Release()
    {
        if (PInvoke.GetCapture() == Hwnd)
        {
            PInvoke.ReleaseCapture();
        }
    }

    public void Dispose()
    {
        if (s_windows.Remove(Handle))
        {
            _input.Access.Closing(Handle);
            PInvoke.DestroyWindow(Hwnd);
        }
    }

    /// <summary>Whether the window has the keyboard.</summary>
    public bool HasKeyboard() => PInvoke.GetFocus() == Hwnd;

    /// <summary>Gives the window the keyboard, if the app made it the foreground window.</summary>
    public bool TakeKeyboard()
    {
        if (PInvoke.GetForegroundWindow() != Hwnd)
        {
            return false;
        }
        if (PInvoke.GetFocus() != Hwnd)
        {
            PInvoke.SetFocus(Hwnd);
        }
        return PInvoke.GetFocus() == Hwnd;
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

    void Moved(LPARAM at)
    {
        if (!_tracking)
        {
            // One request per visit: Windows says once when the pointer leaves the region.
            var track = new TRACKMOUSEEVENT { cbSize = (uint)sizeof(TRACKMOUSEEVENT), dwFlags = TRACKMOUSEEVENT_FLAGS.TME_LEAVE, hwndTrack = Hwnd };
            _tracking = PInvoke.TrackMouseEvent(ref track);
        }
        if (!_onBoard && _region.OnBoard(X(at), Y(at)))
        {
            _onBoard = true;
            // Reached: from now on only the board keeps the pointer.
            _region.Approach(null);
            _pointer.Arrived();
        }
        _pointer.Moved(X(at), Y(at));
    }

    void Left()
    {
        (_tracking, _onBoard) = (false, false);
        _pointer.Left();
    }

    /// <summary>A button went down: beside the board on the way from the edge, it only tucks the board; true if so.</summary>
    bool PressedBeside(LPARAM at)
    {
        if (!_region.Beside(X(at), Y(at)))
        {
            return false;
        }
        _region.Approach(null);
        _pointer.PressedBeside();
        return true;
    }

    void Wheel(WPARAM wParam, bool horizontal)
    {
        INPUT_MESSAGE_SOURCE source;
        var touchpad = PInvoke.GetCurrentInputMessageSource(&source) && source.deviceType == INPUT_MESSAGE_DEVICE_TYPE.IMDT_TOUCHPAD;
        _pointer.Wheel((short)((wParam.Value >> 16) & 0xFFFF), horizontal, touchpad, (wParam.Value & ControlKey) != 0);
    }

    static int X(LPARAM at) => (short)(at.Value & 0xFFFF);

    static int Y(LPARAM at) => (short)((at.Value >> 16) & 0xFFFF);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static LRESULT WndProc(HWND hwnd, uint message, WPARAM wParam, LPARAM lParam)
    {
        try
        {
            if (message == PInvoke.WM_MOUSEACTIVATE)
            {
                return (LRESULT)(nint)PInvoke.MA_NOACTIVATE;
            }
            if (message == PInvoke.WM_DPICHANGED || message == PInvoke.WM_CLOSE)
            {
                // Never closed from the keyboard (Alt+F4): the board owns its windows, and Esc tucks it.
                return default;
            }
            if (!s_windows.TryGetValue((nint)hwnd.Value, out var window))
            {
                return PInvoke.DefWindowProc(hwnd, message, wParam, lParam);
            }
            if (message == PInvoke.WM_GETOBJECT && window._input.Access.Answer(window.Handle, wParam.Value, lParam.Value) is { } answer)
            {
                return (LRESULT)answer;
            }
            if (window.Take(message, wParam, lParam))
            {
                return default;
            }
        }
        catch (Exception e)
        {
            // An exception must never unwind into Windows: it would end the process.
            DevTrace.Write($"board input: message 0x{message:x} failed: {e}");
            return default;
        }
        return PInvoke.DefWindowProc(hwnd, message, wParam, lParam);
    }

    /// <summary>Hands one message to the pointer; false for any it does not take.</summary>
    bool Take(uint message, WPARAM wParam, LPARAM lParam)
    {
        switch (message)
        {
            case PInvoke.WM_MOUSEMOVE:
                Moved(lParam);
                return true;
            case PInvoke.WM_MOUSELEAVE:
                Left();
                return true;
            case PInvoke.WM_LBUTTONDOWN or PInvoke.WM_RBUTTONDOWN or PInvoke.WM_MBUTTONDOWN:
                if (!PressedBeside(lParam))
                {
                    _pointer.Pressed(ButtonOf(message), X(lParam), Y(lParam));
                }
                return true;
            case PInvoke.WM_LBUTTONUP or PInvoke.WM_RBUTTONUP or PInvoke.WM_MBUTTONUP:
                _pointer.Released(ButtonOf(message), X(lParam), Y(lParam));
                return true;
            case PInvoke.WM_MOUSEWHEEL or PInvoke.WM_MOUSEHWHEEL:
                Wheel(wParam, message == PInvoke.WM_MOUSEHWHEEL);
                return true;
            case PInvoke.WM_CAPTURECHANGED when lParam.Value != Handle:
                _pointer.CaptureLost();
                return true;
            case PInvoke.WM_KEYDOWN or PInvoke.WM_SYSKEYDOWN:
                // Bit 30: the key was already down, so this one repeats.
                return _input.Keys.KeyDown((int)wParam.Value, ((lParam.Value >> 30) & 1) != 0);
            case PInvoke.WM_SETFOCUS or PInvoke.WM_KILLFOCUS:
                _input.Keys.FocusChanged(message == PInvoke.WM_SETFOCUS);
                return false;
            default:
                return false;
        }
    }

    static PointerButton ButtonOf(uint message) => message switch
    {
        PInvoke.WM_LBUTTONDOWN or PInvoke.WM_LBUTTONUP => PointerButton.Left,
        PInvoke.WM_RBUTTONDOWN or PInvoke.WM_RBUTTONUP => PointerButton.Right,
        _ => PointerButton.Middle,
    };
}
