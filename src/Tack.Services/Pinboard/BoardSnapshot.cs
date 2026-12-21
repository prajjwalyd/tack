using Tack.Core.Prints;

namespace Tack.Services.Pinboard;

/// <summary>The board as the app has it when the board first asks: the prints in row order, and the look.</summary>
public sealed record BoardSnapshot(IReadOnlyList<Print> Prints, BoardLook Look);
