namespace Tack.Board.Drawing;

/// <summary>
/// A cut of type as the XAML board sets it: Segoe UI Variable's Text cut for
/// notes and its Small cut for the small print, on fixed lines, with a
/// little letter spacing (px).
/// </summary>
sealed record TextStyle(string Family, float Size, int Weight, float LineHeight, float Spacing)
{
    const string Text = "Segoe UI Variable Text";
    const string Small = "Segoe UI Variable Small";

    /// <summary>A note's words, on lines 15 px apart.</summary>
    public static TextStyle Note { get; } = new(Text, 12, 400, 15, 0.05f);

    /// <summary>A link note's domain, at its foot.</summary>
    public static TextStyle Domain { get; } = new(Small, 10, 600, 12, 0.3f);

    /// <summary>A linked file's name, under its thumbnail.</summary>
    public static TextStyle FileName { get; } = new(Small, 11, 500, 14, 0.1f);
}
