namespace Tack.Core;

/// <summary>
/// How a start of Tack that nobody is waiting for says so: Windows' at
/// sign-in, an update's restart, and Settings starting the Tack it belongs
/// to. Such a start stays in the tray; any other was made by the person, who
/// gets Settings, so opening Tack always shows something.
/// </summary>
public static class QuietStart
{
    public const string Argument = "--background";

    /// <summary>Whether Tack was started with <see cref="Argument"/>.</summary>
    public static bool Asked(IEnumerable<string> args) => args.Contains(Argument, StringComparer.OrdinalIgnoreCase);
}
