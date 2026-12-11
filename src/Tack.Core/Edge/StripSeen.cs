using Tack.Core.Geometry;

namespace Tack.Core.Edge;

/// <summary>An edge strip's window as it is now, against what it was made for. Physical px.</summary>
/// <param name="Zone">The zone it was made for.</param>
/// <param name="Placed">Where it came out when made: a monitor of another DPI may round it.</param>
/// <param name="Now">Where its window is now; null when there is no window any more.</param>
/// <param name="Visible">Shown.</param>
/// <param name="Topmost">Still in the topmost band.</param>
public readonly record struct StripSeen(Rect Zone, Rect Placed, Rect? Now, bool Visible, bool Topmost)
{
    /// <summary>Still as it was made: where it was put, shown and topmost.</summary>
    public bool Intact => Now == Placed && Visible && Topmost;
}
