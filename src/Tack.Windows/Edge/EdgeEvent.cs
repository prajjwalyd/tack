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

    /// <summary>Another app's window came to the front with no click off the taskbar: the keyboard, a program, a full-screen app perhaps, or a press on the taskbar.</summary>
    Foreground,

    /// <summary>
    /// Another app's window came to the front while a mouse button was held
    /// off the taskbar (<see cref="Input.Pointer.ClickingOffTaskbar"/>): a click
    /// outside a board that is down. Told as it was then, not as the poller
    /// would find it later, when the button of a quick click is up again.
    /// </summary>
    Clicked,

    /// <summary>The shell says a full-screen app opened or closed, with or without anything new in front.</summary>
    FullScreen,
}
