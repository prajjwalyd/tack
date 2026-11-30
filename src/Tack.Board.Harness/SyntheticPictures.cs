using Tack.Windows.Imaging;

namespace Tack.Board.Harness;

/// <summary>
/// Photo-like pictures for synthetic prints: a gradient between two colours,
/// soft blobs and a little grain, so they compress and look like photos
/// rather than flat colour. The same seed always makes the same picture.
/// </summary>
static class SyntheticPictures
{
    /// <summary>Screenshot-like shapes, cycled through: wide, 4:3, square, tall, very wide, 3:2.</summary>
    static readonly (int W, int H)[] Shapes = [(1600, 900), (1200, 900), (900, 900), (900, 1600), (2100, 900), (1500, 1000)];

    public static Picture Make(int seed)
    {
        var random = new Random(seed);
        var (w, h) = Shapes[seed % Shapes.Length];
        // Drawn at a quarter size and scaled up by the thumbnail encoder: quick, and still photo-like.
        (w, h) = (w / 4, h / 4);
        var bgra = new byte[w * h * 4];
        var a = Colour(random);
        var b = Colour(random);
        var blobs = Enumerable.Range(0, 18).Select(_ => (X: random.Next(w), Y: random.Next(h), R: random.Next(8, 60), C: Colour(random), A: random.Next(30, 110) / 255.0)).ToArray();
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var t = (x + y) / (double)(w + h);
                var (r, g, bl) = (Mix(a.R, b.R, t), Mix(a.G, b.G, t), Mix(a.B, b.B, t));
                foreach (var blob in blobs)
                {
                    var d = Math.Sqrt(((x - blob.X) * (x - blob.X)) + ((y - blob.Y) * (y - blob.Y)));
                    if (d < blob.R)
                    {
                        var k = blob.A * (1 - d / blob.R);
                        (r, g, bl) = (Mix(r, blob.C.R, k), Mix(g, blob.C.G, k), Mix(bl, blob.C.B, k));
                    }
                }
                var grain = random.Next(-10, 11);
                var at = ((y * w) + x) * 4;
                bgra[at] = Byte(bl + grain);
                bgra[at + 1] = Byte(g + grain);
                bgra[at + 2] = Byte(r + grain);
                bgra[at + 3] = 255;
            }
        }
        return new Picture(w, h, bgra);
    }

    static (double R, double G, double B) Colour(Random random) => (random.Next(256), random.Next(256), random.Next(256));

    static double Mix(double from, double to, double t) => from + (to - from) * t;

    static byte Byte(double v) => (byte)Math.Clamp(Math.Round(v), 0, 255);
}
