namespace Tack.Board.Drawing;

/// <summary>A straight line to (<paramref name="X"/>, <paramref name="Y"/>), or with a <paramref name="Radius"/>, a small clockwise arc there.</summary>
readonly record struct IconSegment(float X, float Y, float Radius = 0);
