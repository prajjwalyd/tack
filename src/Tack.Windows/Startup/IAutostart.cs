using Tack.Core.Settings;

namespace Tack.Windows.Startup;

/// <summary>
/// Start with Windows: the Run value for the installed Tack
/// (<see cref="Autostart"/>), the package's startup task for the Store build
/// (<see cref="PackagedAutostart"/>).
/// </summary>
public interface IAutostart
{
    /// <summary>Whether Tack starts with Windows.</summary>
    bool Enabled { get; }

    /// <summary>Why it is off and Tack may not turn it on, if it is.</summary>
    AutostartBlock Block { get; }

    /// <summary>Turns it on or off; done when the task completes, which never fails.</summary>
    Task SetAsync(bool on);

    /// <summary>At startup: follows a moved executable, where that matters.</summary>
    void Refresh();
}
