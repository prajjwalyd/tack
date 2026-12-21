using Tack.Core.Geometry;
using Tack.Core.Pinboard.Words;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Controls;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Board.Hosting;

/// <summary>
/// The broom's tooltip ("Clear 3 items"), as the XAML board's: Windows' own
/// tooltip control over the input window, which watches the pointer there,
/// comes up when it rests on the broom and goes on a press, in the board's
/// light or dark. Made the first time the broom shows, over the input window,
/// and gone with it. UI thread only.
/// </summary>
sealed unsafe class BroomTip : IDisposable
{
    const nuint Tool = 1;

    readonly HWND _owner;
    readonly HWND _tip;

    public BroomTip(nint owner)
    {
        _owner = (HWND)owner;
        var controls = new INITCOMMONCONTROLSEX { dwSize = (uint)sizeof(INITCOMMONCONTROLSEX), dwICC = INITCOMMONCONTROLSEX_ICC.ICC_BAR_CLASSES };
        PInvoke.InitCommonControlsEx(&controls);
        // In the monitor's own pixels, as the input window it shows over.
        var previous = PInvoke.SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        try
        {
            fixed (char* tooltips = PInvoke.TOOLTIPS_CLASS)
            {
                _tip = PInvoke.CreateWindowEx(WINDOW_EX_STYLE.WS_EX_TOPMOST, tooltips, (char*)null,
                    WINDOW_STYLE.WS_POPUP | (WINDOW_STYLE)(PInvoke.TTS_ALWAYSTIP | PInvoke.TTS_NOPREFIX),
                    PInvoke.CW_USEDEFAULT, PInvoke.CW_USEDEFAULT, PInvoke.CW_USEDEFAULT, PInvoke.CW_USEDEFAULT,
                    _owner, HMENU.Null, PInvoke.GetModuleHandle((PCWSTR)null), null);
            }
        }
        finally
        {
            PInvoke.SetThreadDpiAwarenessContext(previous);
        }
        fixed (char* text = "")
        {
            var info = Info(default, text);
            Send(PInvoke.TTM_ADDTOOLW, &info);
        }
    }

    /// <summary>Over <paramref name="broom"/> (physical px on the input window; none while it is hidden), saying it clears <paramref name="count"/>.</summary>
    public void Follow(Rect? broom, int count)
    {
        var rect = broom is { } at ? new RECT(at.X, at.Y, at.X + at.W, at.Y + at.H) : default;
        fixed (char* text = ClearLabels.Tip(count))
        {
            var info = Info(rect, text);
            Send(PInvoke.TTM_NEWTOOLRECTW, &info);
            Send(PInvoke.TTM_UPDATETIPTEXTW, &info);
        }
    }

    /// <summary>Drawn dark, as XAML's tooltip on a dark board, or in Windows' light look.</summary>
    public void Paint(bool dark)
    {
        fixed (char* theme = dark ? "DarkMode_Explorer" : null)
        {
            PInvoke.SetWindowTheme(_tip, theme, null);
        }
    }

    /// <summary>The board went: a tooltip still up goes with it.</summary>
    public void Pop() => PInvoke.SendMessage(_tip, PInvoke.TTM_POP, 0, 0);

    public void Dispose() => PInvoke.DestroyWindow(_tip);

    TTTOOLINFOW Info(RECT rect, char* text) => new()
    {
        cbSize = (uint)sizeof(TTTOOLINFOW),
        uFlags = TOOLTIP_FLAGS.TTF_SUBCLASS,
        hwnd = _owner,
        uId = Tool,
        rect = rect,
        lpszText = text,
    };

    void Send(uint message, TTTOOLINFOW* info) => PInvoke.SendMessage(_tip, message, 0, (nint)info);
}
