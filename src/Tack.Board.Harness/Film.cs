using System.Diagnostics;
using Tack.Board.Hosting;
using Tack.Core.Geometry;
using Tack.Core.Threading;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Board.Harness;

/// <summary>
/// Films a motion for development, frame by frame: the top of the pointer's
/// monitor under the harness's curtain, grabbed once per composed frame
/// (each grab waits for the desktop's next one) on a thread of its own, every
/// <see cref="Step"/>th pixel kept. As with the stills, the curtain lies just
/// under the board's window, so only the harness's own windows are grabbed;
/// whatever another program's window covers above the curtain is blacked out
/// in every frame before it is kept.
/// <see cref="FilmReport"/> says what each frame shows. The board must have
/// been made (revealed once): the curtain goes under its window.
/// </summary>
static unsafe class Film
{
    /// <summary>Every this many pixels across and down are kept: a quarter of each side.</summary>
    public const int Step = 4;

    /// <summary>Before the motion starts, ms: the first frames show the board before it.</summary>
    const int Lead = 300;

    /// <summary>Films <paramref name="ms"/> ms of what <paramref name="start"/> (run on the UI thread) starts, as <paramref name="name"/>.</summary>
    public static void Take(CompositionBoard board, Curtain curtain, IUiQueue ui, string name, int ms, Action start)
    {
        if (board.Window == 0)
        {
            HarnessLog.Write("film: reveal the board once first");
            return;
        }
        var place = BoardPlace.UnderPointer();
        var w = Math.Min(place.Size.W, (int)(1280 * place.Scale));
        var area = new Rect(place.Position.X + (place.Size.W - w) / 2, place.Position.Y, w, (int)(640 * place.Scale));
        curtain.Cover(area, board.Window);
        var thread = new Thread(() =>
        {
            // Never before the curtain is drawn.
            Thread.Sleep(150);
            var frames = Record(area, (HWND)curtain.Handle, Lead + ms, () => ui.Post(() =>
            {
                HarnessLog.Write($"motion: {name}");
                start();
            }));
            ui.Post(curtain.Lift);
            FilmReport.Write(name, frames, area.W / Step, area.H / Step);
        }) { IsBackground = true, Name = "film" };
        thread.Start();
    }

    /// <summary>
    /// Grabs <paramref name="area"/> once a composed frame for <paramref name="ms"/> ms,
    /// calling <paramref name="start"/> after the lead; each frame's time is from then.
    /// </summary>
    static List<(double Ms, byte[] Pixels)> Record(Rect area, HWND curtain, int ms, Action start)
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
                PInvoke.DwmFlush();
                var at = Stopwatch.GetElapsedTime(begun).TotalMilliseconds - Lead;
                var others = Others(curtain, area);
                PInvoke.BitBlt(memory, 0, 0, area.W, area.H, screen, area.X, area.Y, ROP_CODE.SRCCOPY);
                others.AddRange(Others(curtain, area));
                masked.UnionWith(others.Select(o => o.Who));
                var kept = new byte[cols * rows * 4];
                var from = (byte*)bits;
                for (var y = 0; y < rows; y++)
                {
                    for (var x = 0; x < cols; x++)
                    {
                        var src = ((long)y * Step * area.W + x * Step) * 4;
                        var dst = (y * cols + x) * 4;
                        if (others.Any(o => o.Rect.Contains(area.X + x * Step, area.Y + y * Step)))
                        {
                            kept[dst + 3] = 255;
                            continue;
                        }
                        (kept[dst], kept[dst + 1], kept[dst + 2], kept[dst + 3]) = (from[src], from[src + 1], from[src + 2], 255);
                    }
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

    /// <summary>Where other programs' windows above the curtain cover <paramref name="area"/>, physical px.</summary>
    static List<(Rect Rect, string Who)> Others(HWND curtain, Rect area)
    {
        var others = new List<(Rect, string)>();
        var name = stackalloc char[128];
        var own = (uint)Environment.ProcessId;
        for (var w = PInvoke.GetWindow(curtain, GET_WINDOW_CMD.GW_HWNDPREV); !w.IsNull; w = PInvoke.GetWindow(w, GET_WINDOW_CMD.GW_HWNDPREV))
        {
            uint pid;
            _ = PInvoke.GetWindowThreadProcessId(w, &pid);
            if (pid == own || !PInvoke.IsWindowVisible(w) || Cloaked(w) || !PInvoke.GetWindowRect(w, out var r))
            {
                continue;
            }
            if (r.left < area.X + area.W && r.right > area.X && r.top < area.Y + area.H && r.bottom > area.Y)
            {
                var length = PInvoke.GetClassName(w, name, 128);
                var rect = new Rect(r.left, r.top, r.right - r.left, r.bottom - r.top);
                others.Add((rect, $"process {pid}, {new string(name, 0, length)}, {rect}"));
            }
        }
        return others;
    }

    static bool Cloaked(HWND window)
    {
        uint cloaked = 0;
        return PInvoke.DwmGetWindowAttribute(window, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &cloaked, sizeof(uint)).Succeeded && cloaked != 0;
    }
}
