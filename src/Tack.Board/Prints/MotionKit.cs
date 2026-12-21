using Tack.Board.Motion;
using Tack.Core.Pinboard.Motion;

namespace Tack.Board.Prints;

/// <summary>
/// What a print's looks need to move: the board's keyframer and clock, and
/// whether the board is down (nothing eases while it is up), motion is
/// reduced, and prints can be drawn at all. One per frame, shared by every
/// print. UI thread only.
/// </summary>
sealed class MotionKit(Keyframer keyframer, MotionClock clock)
{
    public Keyframer Keyframer { get; } = keyframer;

    /// <summary>The Speed setting's scale, for every duration.</summary>
    public MotionClock Clock { get; } = clock;

    /// <summary>The board is down: looks ease in.</summary>
    public bool Revealed { get; set; }

    /// <summary>Windows asks for less motion: cards keep their tilt and only fade.</summary>
    public bool Reduced { get; set; }

    /// <summary>The devices could not be made: prints show as blank cards.</summary>
    public bool Undrawable { get; set; }
}
