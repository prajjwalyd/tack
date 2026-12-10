using Tack.Core.Geometry;

namespace Tack.Core.Edge;

/// <summary>
/// Whether the window in front is a full-screen app on its monitor, as a video
/// or a game is: it covers the whole monitor, taskbar and all, and has no title
/// bar, and is not maximised. A window maximised under a taskbar that hides
/// itself covers the monitor too, with or without a title bar of its own; the
/// desktop and the taskbars are never full-screen apps. Pure, so it is tested without windows.
/// </summary>
public static class FullScreenWindow
{
    static readonly string[] s_shell = ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd"];

    /// <param name="window">The window's rectangle, screen px.</param>
    /// <param name="monitor">Its monitor's, screen px.</param>
    /// <param name="windowed">It has a title bar (WS_CAPTION) or is maximised: a window, not a full-screen app.</param>
    /// <param name="className">Its window class.</param>
    public static bool Is(Rect window, Rect monitor, bool windowed, string className) =>
        !windowed && !s_shell.Contains(className)
        && window.X <= monitor.X && window.Y <= monitor.Y
        && window.X + window.W >= monitor.X + monitor.W && window.Y + window.H >= monitor.Y + monitor.H;
}
