using Tack.Core.Geometry;

namespace Tack.Core.Edge;

/// <summary>
/// Keeping the edge strips where they belong, on events only. Every
/// <see cref="EdgeNotice"/> makes the strips' thread look at its strips, which
/// are made again only when they no longer match the monitors or a window is
/// no longer as it was made; another window coming to the front also puts them
/// back on top. Pure, so it is tested without windows.
/// </summary>
public static class StripUpkeep
{
    /// <summary>
    /// Whether the strips go back above every other topmost window: when
    /// another window came to the front or a full-screen app opened or closed,
    /// unless a full-screen app is in front, which a strip on top would sit over.
    /// </summary>
    public static bool Raises(EdgeNotice notice, bool fullScreen) =>
        (notice is EdgeNotice.ForegroundChanged or EdgeNotice.FullScreenChanged) && !fullScreen;

    /// <summary>
    /// Whether the strips must be made again: they are not one for each of
    /// <paramref name="zones"/>, in the same order, or one is no longer as it
    /// was made (moved, resized, hidden, no longer topmost, or gone). A zone
    /// whose strip could not be made (<paramref name="failed"/>) is not looked
    /// for until the displays change, so a strip Windows refuses is not tried
    /// over and over.
    /// </summary>
    public static bool Lost(IReadOnlyList<Rect> zones, IReadOnlyList<StripSeen> strips, IReadOnlySet<Rect> failed)
    {
        var wanted = zones.Where(zone => !failed.Contains(zone)).ToList();
        return wanted.Count != strips.Count || strips.Where((strip, i) => strip.Zone != wanted[i] || !strip.Intact).Any();
    }
}
