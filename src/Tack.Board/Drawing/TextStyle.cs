namespace Tack.Board.Drawing;

/// <summary>
/// A cut of the board's type, each with one job; no other file names a
/// family, a size or a spacing. Segoe UI Variable's Text cut is for what is
/// read, notes and what the board itself says, and its Small cut for the small
/// print; on fixed lines, with a little letter spacing (px).
/// </summary>
/// <param name="Baseline">
/// Where the baseline sits on each line, as a share of its height. Three
/// quarters down matches 0.3's fixed lines, measured beside them.
/// </param>
sealed record TextStyle(string Family, float Size, int Weight, float LineHeight, float Spacing, float Baseline = 0.75f)
{
    const string Text = "Segoe UI Variable Text";
    const string Small = "Segoe UI Variable Small";

    /// <summary>The one line of a slip: tall enough to hit Undo on easily.</summary>
    public const float SlipLine = 24;

    /// <summary>A note's words, on lines 15 px apart.</summary>
    public static TextStyle Note { get; } = new(Text, 12, 400, 15, 0.05f);

    /// <summary>What the board itself says: a slip's words, capitals centred on their line.</summary>
    public static TextStyle Slip { get; } = new(Text, 12.5f, 400, SlipLine, 0.1f, 0.69f);

    /// <summary>What the board stresses: the keys to press, Undo, "Drop to pin".</summary>
    public static TextStyle Strong { get; } = Slip with { Weight = 600 };

    /// <summary>A slip's words over several lines.</summary>
    public static TextStyle SlipLines { get; } = Slip with { LineHeight = 18, Baseline = 0.75f };

    /// <summary>A corner button's paper label, heavy as "Drop to pin" is, to read at a glance: one line as high as the label.</summary>
    public static TextStyle Tip { get; } = Strong with { LineHeight = 19, Baseline = 0.73f };

    /// <summary>The age under a hovered print, on the felt.</summary>
    public static TextStyle Caption { get; } = new(Small, 12, 600, 13, 0.1f);

    /// <summary>What a print is, in small print: a link's domain and its whole address, a file's name.</summary>
    public static TextStyle SmallPrint { get; } = new(Small, 11, 500, 13, 0.1f);
}
