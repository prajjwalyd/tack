using System.Globalization;
using Tack.Core.Storage;

namespace Tack;

/// <summary>
/// Switches for measuring and development, read once at start. Each only
/// works for a Tack run against folders of its own (<c>TACK_HOME</c>), never
/// for the installed Tack.
/// </summary>
static class DevSwitches
{
    /// <summary>
    /// <c>TACK_DEBUG_GRACE_MS</c>: how long a tucked board stays warm, in ms,
    /// so a measurement can see the board let go without waiting three minutes.
    /// Null (the board's own grace) otherwise.
    /// </summary>
    public static TimeSpan? Grace(TackPaths paths) =>
        paths.FromHome && int.TryParse(Environment.GetEnvironmentVariable("TACK_DEBUG_GRACE_MS"), NumberStyles.None, CultureInfo.InvariantCulture, out var ms)
            ? TimeSpan.FromMilliseconds(ms)
            : null;
}
