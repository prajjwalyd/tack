namespace Tack.Core.Pinboard.Access;

/// <summary>What one element of the board's screen-reader tree stands for.</summary>
public enum AccessPart
{
    /// <summary>The board: a list of prints.</summary>
    Board,

    /// <summary>One print: an item of the list.</summary>
    Print,

    /// <summary>A print's Keep button.</summary>
    Keep,

    /// <summary>A print's unpin button.</summary>
    Unpin,

    /// <summary>The status line that holds what was last said.</summary>
    Status,

    /// <summary>The one-time tip slip.</summary>
    Tip,

    /// <summary>The tip's words.</summary>
    TipWords,

    /// <summary>The tip's close button.</summary>
    TipClose,

    /// <summary>Open Settings at Updates while a release is available.</summary>
    Update,

    /// <summary>The broom in the felt's corner (Clear board): the list's last child, after the prints.</summary>
    Clear,

    /// <summary>The notice's Undo button, while it offers to put a clear back.</summary>
    Undo,
}
