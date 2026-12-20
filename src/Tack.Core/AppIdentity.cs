namespace Tack.Core;

/// <summary>
/// The names Windows knows Tack by. The release names must stay exactly as
/// Tack 0.2 used them, or an upgraded PC would run the old and the new app at
/// once and start both with Windows. A development build has names of its own,
/// so it runs beside the installed Tack and never touches its autostart.
/// </summary>
/// <param name="MutexName">The single-instance mutex.</param>
/// <param name="RunValueName">The value under HKCU\...\CurrentVersion\Run that starts Tack with Windows.</param>
/// <param name="DisplayName">What the tray icon's tooltip says.</param>
public sealed record AppIdentity(string MutexName, string RunValueName, string DisplayName)
{
    public static AppIdentity Release { get; } = new(@"Local\app.tack.board", "Tack", "Tack");

    public static AppIdentity Development { get; } =
        new(@"Local\app.tack.board.dev", "Tack (development)", "Tack (development)");

    public static AppIdentity For(bool development) => development ? Development : Release;

    /// <summary>
    /// The pipe Settings reaches Tack through, before the user's SID is added
    /// to it. It follows the mutex, so whatever runs as another Tack (a debug
    /// build, a dev instance) has a pipe of its own too.
    /// </summary>
    public string LinkName => WindowName + ".link";

    /// <summary>
    /// The title of Tack's hidden host window: the mutex's name without its
    /// namespace, so a second start of this Tack finds its window and never
    /// another copy's.
    /// </summary>
    public string WindowName => MutexName[(MutexName.IndexOf('\\', StringComparison.Ordinal) + 1)..];

    /// <summary>The mutex that keeps Settings to one window per Tack.</summary>
    public string SettingsMutexName => MutexName + ".settings";

    /// <summary>
    /// These names for one of several copies run side by side, each with its
    /// own data (<paramref name="name"/>; none for the usual one): the mutex,
    /// and with it the pipe and Settings' mutex, get the name added. The Run
    /// value and the tooltip stay.
    /// </summary>
    public AppIdentity Instance(string? name) =>
        name is { Length: > 0 } ? this with { MutexName = $"{MutexName}.{name}" } : this;
}
