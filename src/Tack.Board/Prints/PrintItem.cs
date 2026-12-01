using Tack.Core.Pinboard;
using Tack.Core.Prints;
using Tack.Services.Pinboard;

namespace Tack.Board.Prints;

/// <summary>
/// One print on the board: the print, how it hangs (its resting tilt and pin
/// colour, chosen once), its size and place in the row, what it is doing
/// (waiting hidden for its pin-on, flying in, leaving), and its visuals while
/// it has them (only near the view, and only while the board is made).
/// </summary>
sealed class PrintItem(Print print)
{
    public Print Print { get; set; } = print;

    public string Id => Print.Id;

    /// <summary>The resting tilt, degrees.</summary>
    public double Tilt { get; init; }

    public PinColor PinColor { get; set; }

    /// <summary>Its pin colour has been seen: a clash with a newer neighbour changes the newer one's.</summary>
    public bool Settled { get; set; }

    /// <summary>Its size, the paper border included, logical px.</summary>
    public double W { get; set; }

    public double H { get; set; }

    /// <summary>Its top left in the row's track, logical px (relative to the board's centre).</summary>
    public double X { get; set; }

    public double Y { get; set; }

    /// <summary>Kept out of sight, still in its place, until its pin-on or flight shows it.</summary>
    public bool Hidden { get; set; }

    /// <summary>Unpinned, on its way off the board; no longer in the row.</summary>
    public bool Leaving { get; set; }

    /// <summary>A new capture's flight onto the board, until it has flown or been dropped.</summary>
    public Flight? Flight { get; set; }

    /// <summary>When the board got it, ms on the monotonic clock: the newest of a backlog when the pinning times tie.</summary>
    public long AddedAt { get; } = Environment.TickCount64;

    public PrintVisual? View { get; set; }
}
