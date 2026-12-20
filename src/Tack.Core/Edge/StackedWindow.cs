using Tack.Core.Geometry;

namespace Tack.Core.Edge;

/// <summary>A top-level window on screen, as <see cref="FullScreenMonitors"/> sees it. Physical px.</summary>
/// <param name="Bounds">Its visible frame, screen px.</param>
/// <param name="Topmost">In the topmost band, over every window that is not.</param>
/// <param name="Windowed">It has a title bar or is maximised: a window, not a full-screen app.</param>
/// <param name="ClassName">Its window class.</param>
public readonly record struct StackedWindow(Rect Bounds, bool Topmost, bool Windowed, string ClassName);
