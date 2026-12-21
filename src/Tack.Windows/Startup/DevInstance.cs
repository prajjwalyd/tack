namespace Tack.Windows.Startup;

/// <summary>
/// TACK_DEV_INSTANCE names a copy run beside others, each with its own
/// TACK_HOME, as the picture and measuring scripts do, so it claims a
/// single-instance name and a pipe of its own (<see cref="Core.AppIdentity.Instance"/>).
/// Settings, started by that Tack, inherits the variable and finds it. A
/// release build heeds it only together with TACK_HOME, so a Release build
/// can be measured on folders of its own beside the installed Tack, which
/// keeps the usual name.
/// </summary>
public static class DevInstance
{
    /// <summary>The copy's name, or null for the usual one.</summary>
    public static string? Name
    {
        get
        {
            var name = Environment.GetEnvironmentVariable("TACK_DEV_INSTANCE") is { Length: > 0 } given ? given : null;
#if DEBUG
            return name;
#else
            return Environment.GetEnvironmentVariable("TACK_HOME") is { Length: > 0 } ? name : null;
#endif
        }
    }
}
