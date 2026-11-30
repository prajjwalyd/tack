namespace Tack.Core.Pinboard.Life;

/// <summary>
/// Where the composition board is in its life (see <see cref="BoardLife"/>):
/// nothing made, coming down before its devices are ready, down with its
/// prints drawn, folding up, or hidden but kept warm for the grace period.
/// </summary>
public enum LifeState
{
    /// <summary>Nothing is made: no window, compositor or devices. The next reveal is cold.</summary>
    Cold,

    /// <summary>Down, or coming down, with its frame and blank cards; the devices are being made, or failed.</summary>
    FrameFirst,

    /// <summary>Down, its prints drawn.</summary>
    Shown,

    /// <summary>Folding up; the window hides when the fold is over.</summary>
    Folding,

    /// <summary>Hidden, with everything kept, until the grace period ends or the next reveal.</summary>
    Grace,
}
