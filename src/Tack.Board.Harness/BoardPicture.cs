using Tack.Windows.Capture;
using Tack.Windows.Display;
using Tack.Windows.Imaging;

namespace Tack.Board.Harness;

/// <summary>
/// Saves a picture of the board, as the XAML board's development shot does:
/// only the board's own rectangle and a margin for its shadow, on its
/// monitor, never the rest of the screen.
/// </summary>
static class BoardPicture
{
    const int Margin = 12;

    /// <summary>Saves the board as a PNG at <paramref name="file"/>; false if it is not down.</summary>
    public static bool Save(CompositionBoard board, string file)
    {
        if (board.BoardOnScreen is not { } area)
        {
            return false;
        }
        var grab = area.Inflate(Margin).Intersect(Monitors.At(area.X, area.Y).Bounds);
        if (grab is not { } rect || ScreenGrab.GrabPicture(rect) is not { } picture)
        {
            return false;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, PictureEncoder.PngAsync(picture).GetAwaiter().GetResult());
        return true;
    }
}
