using Tack.Core.Appearance;

namespace Tack.Core.Pinboard.Look;

/// <summary>
/// The colours of the board's paper slips in one theme: the empty board's
/// card, the notices and the one-time tip. They are not notes, but cut from
/// the same paper: a shade off it, with one warm dark ink for all their words
/// (what they stress is only heavier). White paper gives exactly the colours
/// the slips always had; a tinted or dimmed one gets stronger ink where the
/// same ink would read under 7:1.
/// </summary>
/// <param name="Paper">The slip.</param>
/// <param name="Ink">Its words.</param>
public sealed record SlipTones(Rgb Paper, Rgba Ink)
{
    /// <summary>The slips' ink colour; its strength is an alpha of it.</summary>
    public static Rgb InkColour { get; } = new(44, 34, 24);

    const double Strength = 0.82;
    const double MinContrast = 7;

    /// <summary>The slip's paper as the note paper's channels times these: white's #fffefa to #fbfaf7.</summary>
    static readonly double[] OfNoteLight = [0xfb / (double)0xff, 0xfa / (double)0xfe, 0xf7 / (double)0xfa];

    /// <summary>And in the dark theme: #eeebe4 to #e9e6df.</summary>
    static readonly double[] OfNoteDark = [0xe9 / (double)0xee, 0xe6 / (double)0xeb, 0xdf / (double)0xe4];

    /// <summary>The slips' colours on <paramref name="paper"/> in the light or dark theme.</summary>
    public static SlipTones For(NotePaper paper, bool dark) => Of(Rgb.Parse(paper.Preset.Hex), dark);

    /// <summary>The slips' colours on a note paper that is <paramref name="light"/> in the light theme.</summary>
    public static SlipTones Of(Rgb light, bool dark)
    {
        var slip = Cut(PaperTones.Of(light, dark).Paper, dark);
        return new(slip, InkColour.At(InkAlpha(slip)));
    }

    static Rgb Cut(Rgb paper, bool dark)
    {
        var of = dark ? OfNoteDark : OfNoteLight;
        return paper.Times(of[0], of[1], of[2]).Rounded();
    }

    /// <summary>The ink's strength, raised in steps of .01 until it reads on <paramref name="paper"/> at 7:1 (or is opaque).</summary>
    static double InkAlpha(Rgb paper)
    {
        var alpha = Strength;
        while (alpha < 1 && Contrast.Ratio(InkColour.Over(alpha, paper), paper) < MinContrast)
        {
            alpha = Math.Round((alpha + 0.01) * 100, MidpointRounding.AwayFromZero) / 100;
        }
        return alpha;
    }
}
