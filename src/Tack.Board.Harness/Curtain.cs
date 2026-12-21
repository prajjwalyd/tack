using System.ComponentModel;
using Tack.Core.Geometry;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Board.Harness;

/// <summary>
/// A plain grey window of the harness's own, put just under the board's
/// windows while they are filmed or pictured beyond the board's own
/// rectangle (the flight's way, the notice, the tip): the grab then holds
/// nothing but the harness's windows, never what else is on the screen.
/// </summary>
sealed unsafe class Curtain : IDisposable
{
    const string ClassName = "TackBoardHarnessCurtain";

    readonly HWND _hwnd;

    public Curtain()
    {
        var instance = PInvoke.GetModuleHandle((PCWSTR)null);
        fixed (char* name = ClassName)
        {
            var windowClass = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &DefProc,
                hInstance = instance,
                lpszClassName = name,
                hbrBackground = (global::Windows.Win32.Graphics.Gdi.HBRUSH)(nint)PInvoke.CreateSolidBrush(new COLORREF(0x00605c58)).Value,
            };
            PInvoke.RegisterClassEx(&windowClass);
            _hwnd = PInvoke.CreateWindowEx(
                WINDOW_EX_STYLE.WS_EX_TOPMOST | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE | WINDOW_EX_STYLE.WS_EX_TRANSPARENT,
                name, name, WINDOW_STYLE.WS_POPUP, 0, 0, 0, 0, HWND.Null, HMENU.Null, instance, null);
        }
        if (_hwnd.IsNull)
        {
            throw new Win32Exception();
        }
    }

    /// <summary>Covers <paramref name="area"/> (physical px on screen), just under <paramref name="board"/>'s window.</summary>
    public void Cover(Rect area, nint board) =>
        PInvoke.SetWindowPos(_hwnd, (HWND)board, area.X, area.Y, area.W, area.H, SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW);

    /// <summary>The curtain's window: what lies above it in the z-order is in front of it, and in the grab.</summary>
    public nint Handle => _hwnd;

    public void Lift() => PInvoke.ShowWindow(_hwnd, SHOW_WINDOW_CMD.SW_HIDE);

    public void Dispose() => PInvoke.DestroyWindow(_hwnd);

    [System.Runtime.InteropServices.UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    static LRESULT DefProc(HWND hwnd, uint message, WPARAM wParam, LPARAM lParam) => PInvoke.DefWindowProc(hwnd, message, wParam, lParam);
}
