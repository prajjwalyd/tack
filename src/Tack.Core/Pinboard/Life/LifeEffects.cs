namespace Tack.Core.Pinboard.Life;

/// <summary>
/// What the board must do after a step of <see cref="BoardLife"/>. A step can
/// ask for several; the board does them in the order they are declared here,
/// so a rebuild releases before it makes and shows before it moves.
/// </summary>
[Flags]
public enum LifeEffects
{
    None = 0,

    /// <summary>Release everything: visuals, surfaces, the compositor, the devices and the window.</summary>
    Release = 1 << 0,

    /// <summary>A worker finished devices nobody wants any more (the board was released meanwhile): release them.</summary>
    DropDevices = 1 << 1,

    /// <summary>Stop the grace period's timer.</summary>
    StopGrace = 1 << 2,

    /// <summary>Make the compositor, the window and the colour-brush visuals: the felt and the frame, the prints out of sight.</summary>
    MakeFrame = 1 << 3,

    /// <summary>Make the devices on a worker thread, for <see cref="BoardLife.Generation"/>, and decode the prints in view.</summary>
    MakeDevices = 1 << 4,

    /// <summary>Show the window, the board folded and ready to come down.</summary>
    Show = 1 << 5,

    /// <summary>Swing the board down (or slide it, with the Slide setting or under reduced motion) from wherever it is.</summary>
    Open = 1 << 6,

    /// <summary>Put the board down at once, with no motion: a rebuild while it was down.</summary>
    Place = 1 << 7,

    /// <summary>The devices are ready: draw the prints, the felt's wool and the frame's grain.</summary>
    DrawPrints = 1 << 8,

    /// <summary>Fold the board up (or slide it up), from wherever it is.</summary>
    Fold = 1 << 9,

    /// <summary>Hide the window: the fold is over.</summary>
    Hide = 1 << 10,

    /// <summary>Start the grace period's timer: <see cref="BoardLife.Grace"/>.</summary>
    StartGrace = 1 << 11,
}
