using Tack.Windows.Host;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Tack.Windows.Startup;

/// <summary>
/// Tack started while it is already running (from Start, the desktop or the
/// exe): rather than leave unseen, this start asks the running Tack to open
/// Settings, so a person looking for Tack finds it. It finds that Tack's host
/// window by its class and its title, which names the copy
/// (<see cref="Core.AppIdentity.WindowName"/>, so a development copy is never
/// reached), lets its process take the foreground, as this one may having just
/// been started by the person, and posts it <see cref="Message"/>: no pipe to
/// connect, nothing to wait for.
/// </summary>
public static unsafe class SecondLaunch
{
    /// <summary>The message the running Tack hears, registered under a name of its own so no other program's message is taken for it.</summary>
    public static uint Message { get; } = PInvoke.RegisterWindowMessage("app.tack.board.open-settings");

    /// <summary>Asks the Tack whose host window is named <paramref name="windowName"/> to open Settings; false if there is none to ask.</summary>
    public static bool AskToOpenSettings(string windowName)
    {
        var host = PInvoke.FindWindowEx(HWND.Null, HWND.Null, HostWindow.ClassName, windowName);
        if (host.IsNull || Message == 0)
        {
            return false;
        }
        uint pid;
        _ = PInvoke.GetWindowThreadProcessId(host, &pid);
        PInvoke.AllowSetForegroundWindow(pid);
        return PInvoke.PostMessage(host, Message, default, default);
    }
}
