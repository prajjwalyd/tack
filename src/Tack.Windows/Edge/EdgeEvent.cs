namespace Tack.Windows.Edge;

/// <summary>What the edge strips' thread tells the poller.</summary>
internal enum EdgeEvent
{
    /// <summary>The pointer reached a zone, and is there until <see cref="Left"/>.</summary>
    Arrived,

    Left,

    /// <summary>Something carried with a button held came over a zone, until <see cref="DragLeft"/>.</summary>
    DragEntered,

    DragLeft,

    /// <summary>Another app's window came to the front: a click outside a board that is down, or a full-screen app, perhaps.</summary>
    Foreground,

    /// <summary>The shell says a full-screen app opened or closed, with or without anything new in front.</summary>
    FullScreen,
}
