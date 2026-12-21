using Tack.Board.Hosting;
using Tack.Core.Geometry;
using Tack.Core.Threading;
using Tack.Windows.Capture;
using Tack.Windows.Imaging;

namespace Tack.Board.Harness;

/// <summary>
/// Still pictures of the board for development, beyond its own rectangle:
/// the way a snip flies in from the middle of the screen, the notice, the
/// tip and the board's other motions. The harness's own curtain lies under
/// the board meanwhile, so only the harness's windows are grabbed, never the
/// rest of the screen; any other program's window above the curtain as it
/// was grabbed is blacked out of it (<see cref="ForeignWindows"/>).
/// Each still is grabbed on a thread of its own at its time, so the UI thread
/// is never held up.
/// </summary>
static class Stills
{
    /// <summary>Below the board's top, logical px: the snip's way up from the middle of the screen, the notice and the tip.</summary>
    const double Down = 640;

    /// <summary>Grabs a still <paramref name="afterMs"/> ms from now each, named <paramref name="name"/>, into %TEMP%; the curtain comes off after the last.</summary>
    public static void Take(CompositionBoard board, Curtain curtain, IUiQueue ui, string name, params int[] afterMs)
    {
        if (board.BoardOnScreen is not { } area || board.Window == 0)
        {
            HarnessLog.Write("still: the board is not down");
            return;
        }
        var scale = BoardPlace.At(area.X, area.Y).Scale;
        var width = (int)Math.Max(area.W + 80 * scale, 640 * scale);
        var rect = new Rect(area.X + area.W / 2 - width / 2, area.Y, width, (int)(Down * scale));
        curtain.Cover(rect, board.Window);
        var left = afterMs.Length;
        foreach (var ms in afterMs)
        {
            var thread = new Thread(() =>
            {
                // Never before the curtain is drawn.
                Thread.Sleep(Math.Max(120, ms));
                var file = Path.Combine(Path.GetTempPath(), $"tack-board-{name}-{ms:0000}ms-{DateTime.Now:HHmmss}.png");
                var before = ForeignWindows.Over(curtain.Handle, rect);
                var picture = ScreenGrab.GrabPicture(rect);
                List<(Rect Rect, string Who)> over = [.. before, .. ForeignWindows.Over(curtain.Handle, rect)];
                if (picture is not null && over.Count > 0)
                {
                    ForeignWindows.BlackOut(picture, rect, over.Select(o => o.Rect));
                    HarnessLog.Write($"still: {name} {ms}: blacked out {string.Join("; ", over.Select(o => o.Who).Distinct())}");
                }
                if (picture is not null)
                {
                    // When it was grabbed, for timing a motion against it (encoding takes a while).
                    HarnessLog.Write($"grabbed: {name} {ms}");
                    File.WriteAllBytes(file, PictureEncoder.PngAsync(picture).GetAwaiter().GetResult());
                    HarnessLog.Write($"still: {file}");
                }
                if (Interlocked.Decrement(ref left) == 0)
                {
                    ui.Post(curtain.Lift);
                }
            }) { IsBackground = true, Name = "still" };
            thread.Start();
        }
    }

    /// <summary>Runs <paramref name="action"/> on the UI thread <paramref name="ms"/> ms from now, logged as <paramref name="what"/>: a motion started after a still of the board before it.</summary>
    public static void After(IUiQueue ui, int ms, string what, Action action)
    {
        var thread = new Thread(() =>
        {
            Thread.Sleep(ms);
            ui.Post(() =>
            {
                HarnessLog.Write($"motion: {what}");
                action();
            });
        }) { IsBackground = true, Name = "still motion" };
        thread.Start();
    }
}
