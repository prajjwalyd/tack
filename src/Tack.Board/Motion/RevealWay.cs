namespace Tack.Board.Motion;

/// <summary>How the board comes down from the screen edge and goes back up.</summary>
enum RevealWay
{
    /// <summary>On its hinge: it swings down, overshooting flat, and folds back up.</summary>
    Swing,

    /// <summary>Straight down from the edge, settling gently, and straight back up: the Slide setting.</summary>
    Slide,

    /// <summary>Less motion is asked for, whatever the setting: a short plain slide down and up.</summary>
    Reduced,
}
