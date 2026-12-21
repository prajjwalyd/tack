namespace Tack.Link;

/// <summary>
/// The work area of the monitor the board is down on, or would come down on,
/// in physical px, with that monitor's scale (DPI over 96): Settings places
/// itself there, under the board.
/// </summary>
public sealed record BoardMonitor(int X, int Y, int Width, int Height, double Scale);
