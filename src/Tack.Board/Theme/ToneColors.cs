using Tack.Core.Pinboard.Look;
using Windows.UI;

namespace Tack.Board.Theme;

/// <summary>The look's colours as the compositor's colours.</summary>
static class ToneColors
{
    public static Color ToColor(this Rgb colour) => colour.At(1).ToColor();

    public static Color ToColor(this Rgba tone) => Color.FromArgb(
        Rgb.Byte(tone.A * 255), Rgb.Byte(tone.Rgb.R), Rgb.Byte(tone.Rgb.G), Rgb.Byte(tone.Rgb.B));

    /// <summary>The colour of a Windows colour value, opaque.</summary>
    public static Rgb ToRgb(this Color colour) => new(colour.R, colour.G, colour.B);

    /// <summary>A Windows colour as a look tone, its opacity kept.</summary>
    public static Rgba ToRgba(this Color colour) => new(colour.R, colour.G, colour.B, colour.A / 255.0);
}
