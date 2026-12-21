using Microsoft.UI;
using Tack.Core.Pinboard.Look;
using Windows.UI;

namespace Tack.Settings.Sections.Appearance;

/// <summary>
/// The look's colours as XAML's colours, for the swatches. The board has the
/// same few lines for its own drawing; Settings, a program of its own, keeps
/// a copy rather than depend on the board's.
/// </summary>
static class ToneColors
{
    public static Color ToColor(this Rgb colour) => colour.At(1).ToColor();

    public static Color ToColor(this Rgba tone) => ColorHelper.FromArgb(
        Rgb.Byte(tone.A * 255), Rgb.Byte(tone.Rgb.R), Rgb.Byte(tone.Rgb.G), Rgb.Byte(tone.Rgb.B));

    /// <summary>The colour of a Windows colour value, opaque.</summary>
    public static Rgb ToRgb(this Color colour) => new(colour.R, colour.G, colour.B);
}
