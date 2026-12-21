namespace Tack.Board.Drawing;

/// <summary>A rectangle in logical px, for drawing.</summary>
readonly record struct RectF(float X, float Y, float W, float H)
{
    public RectF(double x, double y, double w, double h) : this((float)x, (float)y, (float)w, (float)h)
    {
    }

    public float Right => X + W;

    public float Bottom => Y + H;

    /// <summary>The rect less <paramref name="left"/>, <paramref name="top"/>, <paramref name="right"/> and <paramref name="bottom"/> on each side.</summary>
    public RectF Inset(double left, double top, double right, double bottom) =>
        new(X + (float)left, Y + (float)top, Math.Max(0, W - (float)(left + right)), Math.Max(0, H - (float)(top + bottom)));
}
