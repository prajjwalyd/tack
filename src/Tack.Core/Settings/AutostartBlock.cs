namespace Tack.Core.Settings;

/// <summary>
/// Why Start with Windows is off and Tack may not turn it on: the Store
/// build's startup task can be turned off outside Tack. The Run key never is.
/// </summary>
public enum AutostartBlock
{
    None,

    /// <summary>The person turned it off in Windows Settings > Apps > Startup (or Task Manager); only they can turn it on again.</summary>
    User,

    /// <summary>A policy keeps it off.</summary>
    Policy,
}
