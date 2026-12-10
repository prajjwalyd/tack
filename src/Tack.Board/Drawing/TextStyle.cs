namespace Tack.Board.Drawing;

/// <summary>
/// A cut of type as the XAML board sets it: Segoe UI Variable's Text cut for
/// notes and its Small cut for the small print, on fixed lines, with a
/// little letter spacing (px).
/// </summary>
/// <param name="Baseline">
/// Where the baseline sits on each line, as a share of its height. XAML's
/// fixed lines (BlockLineHeight) put it three quarters down, measured
/// beside them; a line of the font's own height puts it at the font's ascent.
/// </param>
sealed record TextStyle(string Family, float Size, int Weight, float LineHeight, float Spacing, float Baseline = 0.75f)
{
    const string Text = "Segoe UI Variable Text";
    const string Small = "Segoe UI Variable Small";

    /// <summary>Segoe UI's ascent over its ascent and descent: the baseline of a line as tall as the font's own.</summary>
    public const float FontBaseline = 0.8f;

    /// <summary>A note's words, on lines 15 px apart.</summary>
    public static TextStyle Note { get; } = new(Text, 12, 400, 15, 0.05f);

    /// <summary>A link note's domain, at its foot.</summary>
    public static TextStyle Domain { get; } = new(Small, 10, 600, 12, 0.3f);

    /// <summary>A linked file's name, under its thumbnail.</summary>
    public static TextStyle FileName { get; } = new(Small, 11, 500, 14, 0.1f);
}
