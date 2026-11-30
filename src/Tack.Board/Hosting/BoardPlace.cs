using Tack.Windows.Display;
using Tack.Windows.Input;

namespace Tack.Board.Hosting;

/// <summary>
/// Where the board's window goes on a monitor, as the XAML board's
/// <c>Placement</c>: its whole work area, so a capture can later fly in from
/// anywhere without a resize, and short of the taskbar so Windows never takes
/// it for a full-screen app. Physical px; the board hangs from its top.
/// </summary>
/// <param name="MonitorTop">The top of the monitor, not of its work area.</param>
/// <param name="Scale">The monitor's DPI over 96.</param>
public sealed record BoardPlace((int X, int Y) Position, (int W, int H) Size, int MonitorTop, double Scale)
{
    /// <summary>On the monitor holding the point, or the nearest one.</summary>
    public static BoardPlace At(int x, int y)
    {
        var monitor = Monitors.At(x, y);
        var work = monitor.Work;
        return new BoardPlace((work.X, work.Y), (work.W, work.H), monitor.Bounds.Y, monitor.Scale);
    }

    /// <summary>On the monitor under the pointer.</summary>
    public static BoardPlace UnderPointer() => Pointer.Position() is var (x, y) ? At(x, y) : At(0, 0);

    /// <summary>The window's width in logical px.</summary>
    public double LogicalWidth => Size.W / Scale;
}
