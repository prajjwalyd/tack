namespace Tack.Core.Pinboard.Input;

/// <summary>What is under the pointer, from <see cref="BoardHits.At"/>.</summary>
/// <param name="Part">What it is over.</param>
/// <param name="Index">The print's place in the row, or -1 for none.</param>
/// <param name="X">The pointer across the print's slot, logical px from its left (0 for none).</param>
/// <param name="Y">The pointer down the print's slot, logical px from its top (0 for none).</param>
public readonly record struct BoardHit(HitPart Part, int Index, double X, double Y)
{
    public static BoardHit Outside { get; } = new(HitPart.Outside, -1, 0, 0);

    public static BoardHit Felt { get; } = new(HitPart.Felt, -1, 0, 0);

    /// <summary>Over a print or one of its buttons.</summary>
    public bool OnPrint => Index >= 0;
}
