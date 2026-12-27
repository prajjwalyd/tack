using Tack.Core.Pinboard.Look;

namespace Tack.Board.Drawing;

/// <summary>The colours every button on the board shares, a print's round ones and the corners alike.</summary>
static class ButtonTones
{
    /// <summary>A button under the pointer.</summary>
    public static Rgba Lit { get; } = new(255, 255, 255, 0.88);

    /// <summary>An icon on a pale button.</summary>
    public static Rgba Ink { get; } = new(0x2b, 0x26, 0x20, 1);

    /// <summary>Under the pointer, the icon of a button that takes prints off the board.</summary>
    public static Rgba Danger { get; } = new(0xa8, 0x36, 0x2a, 1);
}
