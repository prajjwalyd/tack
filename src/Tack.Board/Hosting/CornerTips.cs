using Tack.Core.Geometry;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Controls;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Board.Hosting;

/// <summary>
/// One Windows tooltip control for both corner buttons, in the board's
/// light or dark. Made when either button first shows. UI thread only.
/// </summary>
sealed unsafe class CornerTips : IDisposable
{
    public const nuint Broom = 1;
    public const nuint Update = 2;

    readonly HWND _owner;
    readonly HWND _tip;

    public CornerTips(nint owner)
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
            var info = Info(Broom, default, text);
            Send(PInvoke.TTM_ADDTOOLW, &info);
            info = Info(Update, default, text);
            Send(PInvoke.TTM_ADDTOOLW, &info);
        }
    }

    /// <summary>The button in input window pixels, or no area while hidden.</summary>
    public void Follow(nuint tool, Rect? button, string label)
    {
        var rect = button is { } at ? new RECT(at.X, at.Y, at.X + at.W, at.Y + at.H) : default;
        fixed (char* text = label)
        {
            var info = Info(tool, rect, text);
            Send(PInvoke.TTM_NEWTOOLRECTW, &info);
            Send(PInvoke.TTM_UPDATETIPTEXTW, &info);
        }
    }

    /// <summary>Drawn dark on a dark board, else in Windows' light look.</summary>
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

    TTTOOLINFOW Info(nuint tool, RECT rect, char* text) => new()
    {
        cbSize = (uint)sizeof(TTTOOLINFOW),
        uFlags = TOOLTIP_FLAGS.TTF_SUBCLASS,
        hwnd = _owner,
        uId = tool,
        rect = rect,
        lpszText = text,
    };

    void Send(uint message, TTTOOLINFOW* info) => PInvoke.SendMessage(_tip, message, 0, (nint)info);
}
