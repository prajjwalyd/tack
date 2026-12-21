namespace Tack.Link.FromSettings;

/// <summary>
/// Settings gained (true) or lost the keyboard focus: while it has it, the
/// board comes down and stays, so a change shows live. Tack lets go of the
/// board when Settings goes, however it goes.
/// </summary>
public sealed record HoldBoard(bool Focused) : LinkMessage;
