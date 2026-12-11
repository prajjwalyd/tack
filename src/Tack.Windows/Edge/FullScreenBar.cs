using System.Runtime.InteropServices;
using Tack.Core.Diagnostics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;

namespace Tack.Windows.Edge;

/// <summary>
/// An appbar that asks for no room, so the shell says when a full-screen app
/// opens or closes (<c>ABN_FULLSCREENAPP</c>) though nothing new comes to the
/// front: a video going full screen and back, a game leaving full screen. It
/// is only registered (<c>ABM_NEW</c>) and never placed (no <c>ABM_SETPOS</c>),
/// so it reserves no screen space and the work area stays as it is. The shell
/// tells of the appbar's monitor, which for one never placed is the primary,
/// as SHQueryUserNotificationState, which the poller and the reveals ask,
/// sees full screen only there; the strips look at every monitor
/// themselves (<see cref="Display.Monitors.FullScreenMonitor"/>). Strips'
/// thread only.
/// </summary>
internal sealed class FullScreenBar(HWND window)
{
    /// <summary>What the shell sends the window, the notification in wParam.</summary>
    public const uint CallbackMessage = PInvoke.WM_APP + 1;

    /// <summary>What Explorer broadcasts to top-level windows when it starts again, its appbars forgotten.</summary>
    public static readonly uint TaskbarCreated = PInvoke.RegisterWindowMessage("TaskbarCreated");

    bool _on;

    /// <summary>Registered with the shell, or removed (<c>ABM_REMOVE</c>).</summary>
    public bool On
    {
        get => _on;
        set
        {
            if (value == _on)
            {
                return;
            }
            var data = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>(), hWnd = window, uCallbackMessage = CallbackMessage };
            if (!value)
            {
                PInvoke.SHAppBarMessage(PInvoke.ABM_REMOVE, ref data);
                _on = false;
                return;
            }
            _on = PInvoke.SHAppBarMessage(PInvoke.ABM_NEW, ref data) != 0;
            if (!_on)
            {
                DevTrace.Write("edge watch: the shell took no appbar; full screen is heard of only as windows come to the front");
            }
        }
    }

    /// <summary>Explorer started again (<see cref="TaskbarCreated"/>): an appbar that was on is registered anew.</summary>
    public void Renew()
    {
        if (_on)
        {
            On = false;
            On = true;
        }
    }

    /// <summary>Whether the message is the shell saying a full-screen app opened or closed.</summary>
    public static bool Says(uint message, WPARAM wParam) => message == CallbackMessage && wParam.Value == PInvoke.ABN_FULLSCREENAPP;
}
