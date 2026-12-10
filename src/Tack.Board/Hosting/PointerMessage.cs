using Tack.Core.Pinboard.Input;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input;

namespace Tack.Board.Hosting;

/// <summary>What a mouse message says: where, which button, and for the wheel how far and from what.</summary>
static unsafe class PointerMessage
{
    /// <summary>MK_CONTROL in a wheel message's keys.</summary>
    const nuint ControlKey = 0x0008;

    public static int X(LPARAM at) => (short)(at.Value & 0xFFFF);

    public static int Y(LPARAM at) => (short)((at.Value >> 16) & 0xFFFF);

    /// <summary>Where a wheel message, which is in screen px, points on <paramref name="window"/>.</summary>
    public static System.Drawing.Point Client(HWND window, LPARAM screen)
    {
        var at = new System.Drawing.Point(X(screen), Y(screen));
        PInvoke.ScreenToClient(window, ref at);
        return at;
    }

    public static PointerButton ButtonOf(uint message) => message switch
    {
        PInvoke.WM_LBUTTONDOWN or PInvoke.WM_LBUTTONUP => PointerButton.Left,
        PInvoke.WM_RBUTTONDOWN or PInvoke.WM_RBUTTONUP => PointerButton.Right,
        _ => PointerButton.Middle,
    };

    /// <summary>A wheel message's turn, whether Ctrl was held, and whether it came from a touchpad.</summary>
    public static (int Delta, bool Control, bool Touchpad) Wheel(WPARAM wParam)
    {
        INPUT_MESSAGE_SOURCE source;
        var touchpad = PInvoke.GetCurrentInputMessageSource(&source) && source.deviceType == INPUT_MESSAGE_DEVICE_TYPE.IMDT_TOUCHPAD;
        return ((short)((wParam.Value >> 16) & 0xFFFF), (wParam.Value & ControlKey) != 0, touchpad);
    }
}
