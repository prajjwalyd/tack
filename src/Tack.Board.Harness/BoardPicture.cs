using Tack.Core.Geometry;
using Tack.Core.Threading;
using Tack.Windows.Capture;
using Tack.Windows.Display;
using Tack.Windows.Imaging;

namespace Tack.Board.Harness;

/// <summary>
/// Saves a picture of the board, as the XAML board's development shot does:
/// only the board's own rectangle and a margin for its shadow, on its
/// monitor, over the harness's curtain, with any other program's window
/// above it blacked out, so nothing else on screen is kept.
/// </summary>
static class BoardPicture
{
    const int Margin = 12;

    /// <summary>
    /// Saves the board as a PNG at <paramref name="file"/> on a thread of its
    /// own once the curtain is drawn, then calls <paramref name="done"/> on the UI
    /// thread with whether it did; false at once if the board is not down.
    /// </summary>
    public static void Save(CompositionBoard board, Curtain curtain, IUiQueue ui, string file, Action<bool> done)
    {
        if (board.BoardOnScreen is not { } area || board.Window == 0
            || area.Inflate(Margin).Intersect(Monitors.At(area.X, area.Y).Bounds) is not { } rect)
        {
            done(false);
            return;
        }
        curtain.Cover(rect, board.Window);
        var thread = new Thread(() =>
        {
            // Never before the curtain is drawn.
            Thread.Sleep(150);
            var saved = Grab(curtain, rect, file);
            ui.Post(() =>
            {
                curtain.Lift();
                done(saved);
            });
        }) { IsBackground = true, Name = "picture" };
        thread.Start();
    }

    static bool Grab(Curtain curtain, Rect rect, string file)
    {
        var before = ForeignWindows.Over(curtain.Handle, rect);
        if (ScreenGrab.GrabPicture(rect) is not { } picture)
        {
            return false;
        }
        List<(Rect Rect, string Who)> over = [.. before, .. ForeignWindows.Over(curtain.Handle, rect)];
        if (over.Count > 0)
        {
            ForeignWindows.BlackOut(picture, rect, over.Select(o => o.Rect));
            HarnessLog.Write($"picture: blacked out {string.Join("; ", over.Select(o => o.Who).Distinct())}");
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, PictureEncoder.PngAsync(picture).GetAwaiter().GetResult());
        return true;
    }
}
