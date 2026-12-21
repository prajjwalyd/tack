namespace Tack.Core.Pinboard.Input;

/// <summary>Where the keyboard can be on the board, in the order Tab visits them.</summary>
public enum KeyStop
{
    /// <summary>The row: a print, or the board itself when it is empty.</summary>
    Row,

    /// <summary>The one-time tip's close button, while the tip shows.</summary>
    Tip,

    /// <summary>The broom in the felt's corner, while there are unkept prints to clear.</summary>
    Clear,

    /// <summary>The notice's Undo button, while it offers to put a clear back.</summary>
    Undo,
}
