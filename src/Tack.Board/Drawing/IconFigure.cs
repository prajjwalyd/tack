namespace Tack.Board.Drawing;

/// <summary>A figure of an <see cref="Icon"/>: where it starts, whether it closes, and its segments.</summary>
sealed record IconFigure((float X, float Y) Start, bool Closed, IconSegment[] Segments);
