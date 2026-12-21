namespace Tack.Core.Pinboard.Input;

/// <summary>What the pointer is over on the board's window.</summary>
public enum HitPart
{
    /// <summary>Off the board and its lift margin: the window does not take the pointer there.</summary>
    Outside,

    /// <summary>The board itself, between prints (the felt, the frame).</summary>
    Felt,

    /// <summary>A print's slot.</summary>
    Print,

    /// <summary>A hovered print's Keep button.</summary>
    Keep,

    /// <summary>A hovered print's unpin button.</summary>
    Unpin,
}
