namespace Tack.Board.Drawing;

/// <summary>
/// A straight line to (<paramref name="X"/>, <paramref name="Y"/>), or with a
/// <paramref name="Radius"/>, an arc there: clockwise and the shorter way
/// round, unless it turns <paramref name="Back"/> or is the <paramref name="Large"/> one.
/// </summary>
readonly record struct IconSegment(float X, float Y, float Radius = 0, bool Back = false, bool Large = false);
