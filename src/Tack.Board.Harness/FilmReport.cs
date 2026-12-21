using System.Globalization;
using Tack.Windows.Imaging;

namespace Tack.Board.Harness;

/// <summary>
/// What a <see cref="Film"/> shows, frame by frame, in the harness's log:
/// when the frame was grabbed (ms from the motion's start), how many of its
/// pixels changed since the frame before ("moved") and how many still differ
/// from the last frame ("off": a print at rest is 0, a blink or a jump after
/// the landing shows as it rising again), and the box around everything that
/// differs from the first frame (in film pixels, <see cref="Film.Step"/>
/// screen pixels each), and how long the UI thread took to answer then
/// ("ui", ms; <see cref="UiProbe"/>) and how many frames the desktop
/// composed in the refreshes since the frame before ("dwm"; <see cref="DwmFrames"/>). The frames themselves go into sheets of
/// <see cref="PerSheet"/> in %TEMP%, read left to right, top to bottom.
/// </summary>
static class FilmReport
{
    const int PerSheet = 24;
    const int Columns = 6;
    const int Gap = 2;

    /// <summary>A pixel differs when its channels differ by more than this, together: compression and dithering stay under it.</summary>
    const int Threshold = 36;

    public static void Write(string name, List<(double Ms, byte[] Pixels)> frames, UiProbe probe, DwmFrames composed, int w, int h)
    {
        if (frames.Count == 0)
        {
            return;
        }
        var (first, last) = (frames[0].Pixels, frames[^1].Pixels);
        for (var i = 0; i < frames.Count; i++)
        {
            var (ms, pixels) = frames[i];
            var moved = i == 0 ? 0 : Count(pixels, frames[i - 1].Pixels);
            var off = Count(pixels, last);
            var box = Box(pixels, first, w, h);
            HarnessLog.Write(string.Create(CultureInfo.InvariantCulture, $"film: {name} {i} t={ms:F0} moved={moved} off={off} box={box} ui={probe.Wait(i):F1} dwm={composed.Since(i)}"));
        }
        var stamp = DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture);
        for (var s = 0; s * PerSheet < frames.Count; s++)
        {
            var file = Path.Combine(Path.GetTempPath(), $"tack-film-{name}-{stamp}-{s}.png");
            File.WriteAllBytes(file, PictureEncoder.PngAsync(Sheet(frames.Skip(s * PerSheet).Take(PerSheet).ToList(), w, h)).GetAwaiter().GetResult());
            HarnessLog.Write($"film: {file} frames {s * PerSheet}-{Math.Min(frames.Count, (s + 1) * PerSheet) - 1}");
        }
    }

    static int Count(byte[] a, byte[] b)
    {
        var count = 0;
        for (var i = 0; i < a.Length; i += 4)
        {
            if (Differs(a, b, i))
            {
                count++;
            }
        }
        return count;
    }

    static string Box(byte[] pixels, byte[] first, int w, int h)
    {
        var (left, top, right, bottom) = (w, h, -1, -1);
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                if (Differs(pixels, first, (y * w + x) * 4))
                {
                    (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
                }
            }
        }
        return right < 0 ? "none" : $"{left},{top},{right - left + 1}x{bottom - top + 1}";
    }

    static bool Differs(byte[] a, byte[] b, int i) =>
        Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]) > Threshold;

    /// <summary>The frames side by side, <see cref="Columns"/> to a row, on white.</summary>
    static Picture Sheet(List<(double Ms, byte[] Pixels)> frames, int w, int h)
    {
        var rows = (frames.Count + Columns - 1) / Columns;
        var (sw, sh) = (Columns * (w + Gap), rows * (h + Gap));
        var sheet = new byte[sw * sh * 4];
        Array.Fill(sheet, (byte)255);
        for (var i = 0; i < frames.Count; i++)
        {
            var (ox, oy) = (i % Columns * (w + Gap), i / Columns * (h + Gap));
            for (var y = 0; y < h; y++)
            {
                Buffer.BlockCopy(frames[i].Pixels, y * w * 4, sheet, ((oy + y) * sw + ox) * 4, w * 4);
            }
        }
        return new Picture(sw, sh, sheet);
    }
}
