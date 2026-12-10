using Tack.Core.Geometry;

namespace Tack.Windows.Edge;

/// <summary>The outcome of one look at the pointer.</summary>
/// <param name="Action">What the app is asked to do.</param>
/// <param name="Wait">How long until the next look; null to wait to be told.</param>
internal readonly record struct Decision(EdgeAction Action, TimeSpan? Wait)
{
    /// <summary>For a reveal: the strip of the top edge the pointer rested on (screen px).</summary>
    public Rect From { get; init; }

    /// <summary>Nothing to do and nothing to watch until something is heard.</summary>
    public static Decision Park => new(EdgeAction.None, null);

    public static Decision After(TimeSpan wait) => new(EdgeAction.None, wait);
}
