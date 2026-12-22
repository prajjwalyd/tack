namespace Tack.Link.FromSettings;

/// <summary>The settings that are a plain on or off, as <see cref="SetSwitch"/> names them.</summary>
public enum SettingSwitch
{
    /// <summary>The pin and pop sounds.</summary>
    Sound,

    /// <summary>Revealing the board at the top edge.</summary>
    EdgeReveal,

    /// <summary>A Snipping Tool capture flying onto the board.</summary>
    Flight,

    /// <summary>Looking for a new version once when Tack starts.</summary>
    UpdatesCheck,

    /// <summary>Serving the board to the person's phone.</summary>
    Phone,

    /// <summary>Starting Tack with Windows: the Run value, not board.json.</summary>
    Autostart,

    /// <summary>The board sliding straight down rather than swinging down on its hinge.</summary>
    Slide,

    /// <summary>The welcome at the top of Settings, still to be shown: Settings turns it off once it has shown it.</summary>
    Welcome,

    /// <summary>Automatically pinning copied text and images.</summary>
    PinCopies,
}
