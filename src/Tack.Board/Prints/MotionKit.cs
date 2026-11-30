using Tack.Board.Motion;
using Tack.Core.Pinboard.Motion;

namespace Tack.Board.Prints;

/// <summary>
/// What a print's looks need to move: the board's keyframer and clock, and
/// whether the board is down (nothing eases while it is up) and motion is
/// reduced. One per frame, shared by every print. UI thread only.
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
}
