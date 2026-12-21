using System.Diagnostics;
using Tack.Board.Hosting;
using Tack.Core.Geometry;
using Tack.Core.Threading;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace Tack.Board.Harness;

/// <summary>
/// Films a motion for development, frame by frame: the top of the pointer's
/// monitor (as wide as the board and its shadow, at least 1280 logical px)
/// under the harness's curtain, grabbed once per composed frame
/// (each grab waits for the desktop's next one) on a thread of its own, every
/// <see cref="Step"/>th pixel kept. As with the stills, the curtain lies just
/// under the board's window, so only the harness's own windows are grabbed;
/// whatever another program's window covers above the curtain is blacked out
/// in every frame before it is kept. Each frame also asks the UI thread to
/// answer, and keeps how long it took: a stall there shows against the motion;
/// and how many frames the desktop composed since the frame before.
/// <see cref="FilmReport"/> says what each frame shows. The board must have
/// been made (revealed once): the curtain goes under its window.
/// </summary>
static unsafe class Film
{
    /// <summary>Every this many pixels across and down are kept: a quarter of each side.</summary>
    public const int Step = 4;

    /// <summary>Before the motion starts, ms: the first frames show the board before it.</summary>
    const int Lead = 300;

    /// <summary>Past each side of the board, logical px: its shadow, and a little curtain beyond.</summary>
    const int Reach = 64;

    /// <summary>
    /// Films <paramref name="ms"/> ms of what <paramref name="start"/> (run on the UI thread) starts, as <paramref name="name"/>,
    /// <paramref name="down"/> logical px down from the top: less is grabbed sooner, so more of the frames are kept.
    /// </summary>
    public static void Take(CompositionBoard board, Curtain curtain, IUiQueue ui, string name, int ms, Action start, int down = 640)
    {
        if (board.Window == 0)
        {
            HarnessLog.Write("film: reveal the board once first");
            return;
        }
        var place = BoardPlace.UnderPointer();
        var shown = board.BoardOnScreen is { } rect ? rect.W + (int)(2 * Reach * place.Scale) : 0;
        var w = Math.Min(place.Size.W, Math.Max((int)(1280 * place.Scale), shown));
        var area = new Rect(place.Position.X + (place.Size.W - w) / 2, place.Position.Y, w, (int)(down * place.Scale));
        curtain.Cover(area, board.Window);
        var thread = new Thread(() =>
        {
            // Never before the curtain is drawn.
            Thread.Sleep(150);
            var probe = new UiProbe(ui);
            var composed = new DwmFrames();
            var frames = Record(area, curtain.Handle, Lead + ms, probe, composed, () => ui.Post(() =>
            {
                HarnessLog.Write($"motion: {name}");
                start();
            }));
            // The last frames' answers come once the UI thread is free.
            var answered = new ManualResetEventSlim();
            ui.Post(() =>
            {
                curtain.Lift();
                answered.Set();
            });
            answered.Wait(TimeSpan.FromSeconds(2));
            FilmReport.Write(name, frames, probe, composed, area.W / Step, area.H / Step);
        }) { IsBackground = true, Name = "film" };
        thread.Start();
    }

    /// <summary>
    /// Grabs <paramref name="area"/> once a composed frame for <paramref name="ms"/> ms,
    /// calling <paramref name="start"/> after the lead; each frame's time is from then,
    /// and each asks <paramref name="probe"/> how long the UI thread takes to answer
    /// and notes in <paramref name="composed"/> how many frames the desktop composed.
    /// </summary>
    static List<(double Ms, byte[] Pixels)> Record(Rect area, nint curtain, int ms, UiProbe probe, DwmFrames composed, Action start)
    {
        var frames = new List<(double, byte[])>();
        var (cols, rows) = (area.W / Step, area.H / Step);
        var screen = PInvoke.GetDC(HWND.Null);
        var memory = PInvoke.CreateCompatibleDC(screen);
        var info = new BITMAPINFO
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)sizeof(BITMAPINFOHEADER),
                biWidth = area.W,
                biHeight = -area.H,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = (uint)BI_COMPRESSION.BI_RGB,
            },
        };
        void* bits;
        var dib = PInvoke.CreateDIBSection(memory, &info, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
        var previous = PInvoke.SelectObject(memory, (HGDIOBJ)dib.Value);
        var masked = new HashSet<string>();
        try
        {
            var begun = Stopwatch.GetTimestamp();
            var started = false;
            while (Stopwatch.GetElapsedTime(begun).TotalMilliseconds is var now && now < ms)
            {
                if (!started && now >= Lead)
                {
                    started = true;
                    start();
                }
                probe.Ask(frames.Count);
                PInvoke.DwmFlush();
                composed.Mark();
                var at = Stopwatch.GetElapsedTime(begun).TotalMilliseconds - Lead;
                var others = ForeignWindows.Over(curtain, area);
                PInvoke.BitBlt(memory, 0, 0, area.W, area.H, screen, area.X, area.Y, ROP_CODE.SRCCOPY);
                others.AddRange(ForeignWindows.Over(curtain, area));
                masked.UnionWith(others.Select(o => o.Who));
                var kept = new byte[cols * rows * 4];
                var from = (byte*)bits;
                for (var y = 0; y < rows; y++)
                {
                    for (var x = 0; x < cols; x++)
                    {
                        var src = ((long)y * Step * area.W + x * Step) * 4;
                        var dst = (y * cols + x) * 4;
                        (kept[dst], kept[dst + 1], kept[dst + 2], kept[dst + 3]) = (from[src], from[src + 1], from[src + 2], 255);
                    }
                    // Whatever another program's window covers goes black.
                    BlackOut(kept, y, cols, area, others.Select(o => o.Rect));
                }
                frames.Add((at, kept));
            }
        }
        finally
        {
            PInvoke.SelectObject(memory, previous);
            PInvoke.DeleteObject((HGDIOBJ)dib.Value);
            PInvoke.DeleteDC(memory);
            _ = PInvoke.ReleaseDC(HWND.Null, screen);
        }
        foreach (var other in masked)
        {
            HarnessLog.Write($"film: blacked out another program's window: {other}");
        }
        return frames;
    }

    /// <summary>Blacks out the kept pixels of row <paramref name="y"/> that <paramref name="rects"/> cover (physical px on screen).</summary>
    static void BlackOut(byte[] kept, int y, int cols, Rect area, IEnumerable<Rect> rects)
    {
        var at = area.Y + y * Step;
        foreach (var rect in rects.Where(r => at >= r.Y && at < r.Y + r.H))
        {
            var from = Math.Clamp((int)Math.Ceiling((rect.X - area.X) / (double)Step), 0, cols);
            var to = Math.Clamp((int)Math.Ceiling((rect.X + rect.W - area.X) / (double)Step), 0, cols);
            Array.Clear(kept, (y * cols + from) * 4, (to - from) * 4);
            for (var x = from; x < to; x++)
            {
                kept[(y * cols + x) * 4 + 3] = 255;
            }
        }
    }
}
