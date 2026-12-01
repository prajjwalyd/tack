using System.Diagnostics;
using Tack.Board.Hosting;
using Tack.Core.Geometry;
using Tack.Core.Threading;
using Tack.Windows.Capture;
using Tack.Windows.Imaging;

namespace Tack.Board.Harness;

/// <summary>
/// Short frame grabs of the board for development: the board, the way a
/// snip flies in from the middle of the screen, the notice and the tip, a
/// frame about every <see cref="EveryMs"/> for <see cref="Seconds"/>, as JPEGs in a
/// new folder under %TEMP%. The harness's own curtain lies under the board
/// meanwhile, so only the harness's windows are grabbed. Grabbing runs on a
/// thread of its own, so the board's UI thread is never held up.
/// </summary>
static class Film
{
    const int EveryMs = 40;
    const double Seconds = 2.6;

    /// <summary>Below the board's top, logical px: the snip's way up from the middle of the screen, the notice and the tip.</summary>
    const double Down = 640;

    /// <summary>Starts filming now; <paramref name="started"/> runs on the UI thread once the curtain is up and the first frame is taken.</summary>
    public static void Start(CompositionBoard board, Curtain curtain, IUiQueue ui, Action started)
    {
        if (board.BoardOnScreen is not { } area || board.Window == 0)
        {
            HarnessLog.Write("film: the board is not down");
            return;
        }
        var scale = BoardPlace.At(area.X, area.Y).Scale;
        var width = (int)Math.Max(area.W + 80 * scale, 640 * scale);
        var rect = new Rect(area.X + area.W / 2 - width / 2, area.Y, width, (int)(Down * scale));
        curtain.Cover(rect, board.Window);
        var folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"tack-board-film-{DateTime.Now:yyyyMMdd-HHmmss}")).FullName;
        var thread = new Thread(() => Grab(rect, folder, ui, started, curtain)) { IsBackground = true, Name = "film" };
        thread.Start();
    }

    static void Grab(Rect rect, string folder, IUiQueue ui, Action started, Curtain curtain)
    {
        // The curtain is drawn before the first frame.
        Thread.Sleep(150);
        var clock = Stopwatch.StartNew();
        var frame = 0;
        while (clock.Elapsed.TotalSeconds < Seconds)
        {
            var at = clock.ElapsedMilliseconds;
            if (ScreenGrab.GrabPicture(rect) is { } picture)
            {
                // A JPEG at most 1400 px across: quick to write, so the frames come close together.
                File.WriteAllBytes(Path.Combine(folder, $"{frame:00}-{at:0000}ms.jpg"), PictureEncoder.JpegAsync(picture, Math.Min(1400, Math.Max(rect.W, rect.H)), 85).GetAwaiter().GetResult());
            }
            if (frame++ == 0)
            {
                ui.Post(started);
            }
            var wait = EveryMs - (int)(clock.ElapsedMilliseconds - at);
            if (wait > 0)
            {
                Thread.Sleep(wait);
            }
        }
        ui.Post(curtain.Lift);
        HarnessLog.Write($"film: {frame} frames in {folder}");
    }
}
