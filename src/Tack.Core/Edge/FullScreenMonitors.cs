using Tack.Core.Geometry;

namespace Tack.Core.Edge;

/// <summary>
/// Which monitors have a full-screen app in front, each on its own: a video
/// or a game full screen on one leaves the others' edge alone, whichever has
/// the keyboard. In front on a monitor is the first window from the top of
/// the z-order that shows on it, passing over topmost windows that leave
/// some of it uncovered (a taskbar, a notification, a picture-in-picture),
/// which sit over a full-screen app as they sit over any other. It is a
/// full-screen app as <see cref="FullScreenWindow"/> says. Pure, so it is
/// tested without windows.
/// </summary>
public static class FullScreenMonitors
{
    /// <param name="monitors">The monitors to look at, whole, screen px.</param>
    /// <param name="windows">The visible top-level windows that are not Tack's, from the top of the z-order down.</param>
    public static List<Rect> Of(IEnumerable<Rect> monitors, IReadOnlyList<StackedWindow> windows) =>
        [.. monitors.Where(monitor => InFront(monitor, windows) is { } front
            && FullScreenWindow.Is(front.Bounds, monitor, front.Windowed, front.ClassName))];

    /// <summary>The window in front on <paramref name="monitor"/>, or null for none.</summary>
    static StackedWindow? InFront(Rect monitor, IReadOnlyList<StackedWindow> windows)
    {
        foreach (var window in windows)
        {
            if (window.Bounds.Intersect(monitor) is { } shown && (!window.Topmost || shown == monitor))
            {
                return window;
            }
        }
        return null;
    }
}
