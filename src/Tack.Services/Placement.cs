using Tack.Core.Geometry;
using Tack.Core.Reveal;
using Tack.Windows.Display;
using Tack.Windows.Input;

namespace Tack.Services;

/// <summary>
/// Where the board's window goes on a monitor: its whole work area. Being that
/// tall lets a capture fly in from anywhere without a resize, which can flash,
/// and stopping short of the taskbar keeps Windows from taking it for a
/// full-screen app. Physical px.
/// </summary>
/// <param name="Scale">The monitor's DPI over 96.</param>
public sealed record Placement((int X, int Y) Position, (int W, int H) Size, double Scale)
{
    /// <summary>
    /// After an edge reveal, the way from the strip of the edge to the board
    /// (<see cref="EdgeApproach"/>), relative to the window: the board takes
    /// the pointer there too until the pointer reaches it. Null otherwise.
    /// </summary>
    public Rect? Approach { get; init; }

    /// <summary>After an edge reveal, the strip of the edge it came from (screen px); null otherwise.</summary>
    public Rect? Strip { get; init; }

    /// <summary>On the monitor holding the point, or the nearest one.</summary>
    public static Placement At(int x, int y)
    {
        var monitor = Monitors.At(x, y);
        var work = monitor.Work;
        return new Placement((work.X, work.Y), (work.W, work.H), monitor.Scale);
    }

    /// <summary>On the monitor under the pointer.</summary>
    public static Placement UnderPointer() => Pointer.Position() is var (x, y) ? At(x, y) : At(0, 0);
}
