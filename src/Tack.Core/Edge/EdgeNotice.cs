namespace Tack.Core.Edge;

/// <summary>
/// What Windows tells the edge strips' thread that can leave a strip lost
/// while the board sits tucked for days. Each is heard as it happens.
/// </summary>
public enum EdgeNotice
{
    /// <summary>A monitor came or went, or one changed its resolution, place or scale.</summary>
    DisplaysChanged,

    /// <summary>A strip was moved, resized or hidden, by Windows or anyone else.</summary>
    StripMoved,

    /// <summary>The session was unlocked, or came back to this console.</summary>
    SessionBack,

    /// <summary>The PC woke from sleep.</summary>
    Resumed,

    /// <summary>The display came back on (or dimmed) after being off.</summary>
    DisplayOn,

    /// <summary>Another app's window came to the front: a topmost one may now lie over a strip.</summary>
    ForegroundChanged,

    /// <summary>The shell says a full-screen app opened or closed, though nothing new came to the front (a video going full screen and back).</summary>
    FullScreenChanged,
}
