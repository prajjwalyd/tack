namespace Tack.Core.Pinboard.Look;

/// <summary>
/// How finely the board's prints, words and icons are painted: with twice the
/// pixels they cover on screen. Painted at the screen's own pixels, a picture
/// is sharp only where it lands exactly on them, and most do not: at 125 % a
/// print hangs 16.25 px down, and it is tilted. With pixels to spare it stays
/// crisp wherever it is.
/// </summary>
public static class PaintDetail
{
    const double Finer = 2;

    /// <summary>No finer than this: a very dense screen hides the rest, and each picture's memory grows with its square.</summary>
    const double Most = 3;

    /// <summary>The pixels to paint per logical px on a screen with <paramref name="scale"/> physical px per logical px, never fewer than the screen has.</summary>
    public static double Of(double scale) => Math.Max(scale, Math.Min(Finer * scale, Most));
}
