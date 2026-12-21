namespace Tack.Core.Pinboard.Look;

/// <summary>
/// The ink of a notice slip's Undo and its countdown line: the board's felt,
/// so the slip belongs to the board it hangs from, darkened just enough to
/// read on the slip's paper. A felt that reads already is used as it is.
/// </summary>
public static class SlipInk
{
    /// <summary>The least contrast the ink keeps with the paper: WCAG's for text.</summary>
    public const double MinContrast = 4.5;

    /// <summary>How much darker each step makes the felt.</summary>
    const double Step = 0.02;

    static readonly Rgb Black = new(0, 0, 0);

    /// <summary>
    /// <paramref name="felt"/>, mixed with black a step at a time (keeping its
    /// hue) until it reads on <paramref name="paper"/> at
    /// <see cref="MinContrast"/>; black if even that would not.
    /// </summary>
    public static Rgb On(Rgb felt, Rgb paper)
    {
        for (var share = 1.0; share > 0; share = Math.Round(share - Step, 2))
        {
            var ink = felt.Mix(share, Black).Rounded();
            if (Contrast.Ratio(ink, paper) >= MinContrast)
            {
                return ink;
            }
        }
        return Black;
    }
}
