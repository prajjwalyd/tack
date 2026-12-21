namespace Tack.Link.FromSettings;

/// <summary>How big the board is drawn, a percentage (<see cref="Core.Settings.BoardSizes"/>); Tack snaps it to a size there is.</summary>
public sealed record SetBoardSize(int Percent) : LinkMessage;
