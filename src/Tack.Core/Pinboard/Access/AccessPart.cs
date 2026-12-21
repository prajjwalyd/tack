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
}
