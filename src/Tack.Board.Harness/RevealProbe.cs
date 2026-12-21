using System.Diagnostics;
using System.Globalization;
using Tack.Core.Geometry;
using Tack.Windows.Capture;

namespace Tack.Board.Harness;

/// <summary>
/// How far down the board reaches, read off the screen as fast as it can be:
/// a column of pixels down the board's middle, over the harness's curtain, and
/// the lowest that is not the curtain's grey. Each change is logged with the
/// ms since the probe started, so a jump in the board's motion shows as a jump
/// in its reach. Only the harness's own windows are under the column.
/// </summary>
static class RevealProbe
{
    /// <summary>The curtain's grey, as the screen gives it back: blue, green, red.</summary>
    static readonly (byte B, byte G, byte R) Grey = (0x60, 0x5c, 0x58);

    /// <summary>How far from the grey a pixel must be to be the board, all three together: the shadow's faint edge is not.</summary>
    const int Apart = 48;

    /// <summary>Reads <paramref name="column"/> (physical px on screen, one wide) for <paramref name="ms"/> ms on a thread of its own, then runs <paramref name="done"/>.</summary>
    public static void Run(Rect column, int ms, Action done)
    {
        var thread = new Thread(() =>
        {
            var clock = Stopwatch.StartNew();
            var last = int.MinValue;
            while (clock.ElapsedMilliseconds < ms)
            {
                if (ScreenGrab.GrabPicture(column) is not { } picture)
                {
                    continue;
                }
                var reach = Reach(picture.Bgra, picture.Height);
                if (reach != last)
                {
                    HarnessLog.Write(string.Create(CultureInfo.InvariantCulture, $"probe: reach={reach} at={clock.Elapsed.TotalMilliseconds:F1}"));
                    last = reach;
                }
            }
            done();
        }) { IsBackground = true, Name = "probe" };
        thread.Start();
    }

    /// <summary>The lowest row of a one-pixel column that is not the curtain, counted from 1; 0 if none is.</summary>
    static int Reach(byte[] bgra, int height)
    {
        for (var y = height - 1; y >= 0; y--)
        {
            var at = y * 4;
            if (Math.Abs(bgra[at] - Grey.B) + Math.Abs(bgra[at + 1] - Grey.G) + Math.Abs(bgra[at + 2] - Grey.R) > Apart)
            {
                return y + 1;
            }
        }
        return 0;
    }
}
