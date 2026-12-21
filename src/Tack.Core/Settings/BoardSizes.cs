namespace Tack.Core.Settings;

/// <summary>
/// How big the board is drawn, as a percentage of its usual size: the frame,
/// the felt, the prints, their pins and words, all in proportion, drawn at
/// that size rather than stretched. A few stops only, from a little smaller
/// than usual (still legible at 100% scaling: the smallest words stay over
/// 9 px) to a third larger (on a 1366 × 768 screen at 100% the board then
/// takes about a quarter of the height).
/// </summary>
public static class BoardSizes
{
    /// <summary>The board as it always was.</summary>
    public const int Default = 100;

    /// <summary>The sizes there are, smallest first; Settings' slider snaps to these.</summary>
    public static IReadOnlyList<int> Stops { get; } = [85, 100, 115, 130];

    /// <summary>The stop nearest <paramref name="percent"/>: a value from a hand-edited board.json or an older stop fits the board's own.</summary>
    public static int Snap(int percent)
    {
        var nearest = Default;
        foreach (var stop in Stops)
        {
            if (Math.Abs(stop - percent) < Math.Abs(nearest - percent))
            {
                nearest = stop;
            }
        }
        return nearest;
    }

    /// <summary>What the board's sizes are multiplied by at <paramref name="percent"/>: 1 as it always was.</summary>
    public static double Scale(int percent) => Snap(percent) / 100.0;
}
