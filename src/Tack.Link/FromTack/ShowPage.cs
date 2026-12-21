namespace Tack.Link.FromTack;

/// <summary>
/// Settings was opened again while it is open: from the tray, or by a device
/// asking to use the board.
/// </summary>
/// <param name="Page">Where to go (<see cref="Core.Settings.SettingsRoute"/>); null to stay where it is.</param>
/// <param name="Quietly">
/// Without taking the keyboard: the window stays where it is and flashes its
/// taskbar button, so a key the person was about to press elsewhere cannot
/// answer what it shows.
/// </param>
/// <param name="Monitor">Where the board is now, to move under it again.</param>
public sealed record ShowPage(string? Page, bool Quietly, BoardMonitor Monitor) : LinkMessage;
