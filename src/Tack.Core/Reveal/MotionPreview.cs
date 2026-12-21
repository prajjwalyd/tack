namespace Tack.Core.Reveal;

/// <summary>What the board plays when a motion setting is changed in Settings, so the person sees what they chose.</summary>
public enum MotionPreview
{
    /// <summary>Nothing: the flight was turned off, or less motion is asked for.</summary>
    None,

    /// <summary>The board comes down the way it now goes (sliding, or swinging on its hinge), holds a moment and goes back up.</summary>
    Reveal,

    /// <summary>The board comes down and a card flies onto it from the middle of the screen, as a fresh snip does.</summary>
    Flight,
}
