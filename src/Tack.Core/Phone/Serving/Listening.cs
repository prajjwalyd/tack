namespace Tack.Core.Phone.Serving;

/// <summary>
/// Whether a device may hold a stream of changes, and what it hears there:
/// an allowed device hears every change, and one waiting for the user's
/// answer only what concerns it.
/// </summary>
public enum Listening
{
    /// <summary>It may not listen: its stream ends.</summary>
    No,

    /// <summary>It waits for the user's answer, and hears only that.</summary>
    Waiting,

    /// <summary>It was allowed, and hears every change.</summary>
    Allowed,
}
