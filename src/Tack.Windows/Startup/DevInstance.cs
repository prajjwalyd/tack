namespace Tack.Windows.Startup;

/// <summary>
/// Development builds: TACK_DEV_INSTANCE names a copy run beside others, each
/// with its own TACK_HOME, as the picture scripts do, so it claims a
/// single-instance name and a pipe of its own (<see cref="Core.AppIdentity.Instance"/>).
/// Settings, started by that Tack, inherits the variable and finds it.
/// </summary>
public static class DevInstance
{
    /// <summary>The copy's name, or null for the usual one (and always in a release build).</summary>
    public static string? Name
    {
        get
        {
#if DEBUG
            return Environment.GetEnvironmentVariable("TACK_DEV_INSTANCE") is { Length: > 0 } name ? name : null;
#else
            return null;
#endif
        }
    }
}
