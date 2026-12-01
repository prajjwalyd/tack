using Tack.Core.Prints;

namespace Tack.Core.Pinboard.Access;

/// <summary>A print the board's list holds, and its place in the whole row (0 first).</summary>
public readonly record struct AccessPrint(Print Print, int Index);
