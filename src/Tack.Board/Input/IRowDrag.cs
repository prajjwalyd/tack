using Tack.Board.Prints;

namespace Tack.Board.Input;

/// <summary>
/// What carries a print along the row for the pointer (<see cref="PrintDrags"/>).
/// Points are logical px on the board's window. UI thread only.
/// </summary>
interface IRowDrag
{
    /// <summary>Starts carrying <paramref name="item"/>, grabbed <paramref name="grab"/> px from its left edge, the pointer at <paramref name="x"/>; false if it has nowhere to go.</summary>
    bool Start(PrintItem item, double grab, double x);

    /// <summary>The pointer moved along to <paramref name="x"/>.</summary>
    void Moved(double x);

    /// <summary>Let go: the print stays where it was carried to, and the app hears the new order.</summary>
    void Drop();

    /// <summary>Given up: the row goes back as it was.</summary>
    void Cancel();
}
