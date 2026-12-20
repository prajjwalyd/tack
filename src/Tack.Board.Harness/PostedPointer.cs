using System.Diagnostics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace Tack.Board.Harness;

/// <summary>
/// A drag scripted on the board's own input window: the press, the pointer's
/// moves, Esc and the release are posted to that window as Windows sends
/// them, each at its time from a thread of its own, so the UI thread is never
/// held up. The real pointer is never moved and no other window hears
/// anything. Points are physical px on the window.
/// </summary>
static class PostedPointer
{
    /// <summary>MK_LBUTTON: a mouse message's flag for the left button held.</summary>
    const nuint MkLButton = 0x0001;

    /// <summary>What a step posts: the left button down or up, a move, or Esc.</summary>
    public enum Act
    {
        Down,
        Move,
        Up,
        Escape,
    }

    /// <summary>One step, <paramref name="Ms"/> after the script starts.</summary>
    public readonly record struct Step(int Ms, Act Act, int X = 0, int Y = 0);

    /// <summary>Moves from (<paramref name="x0"/>, <paramref name="y0"/>) to (<paramref name="x1"/>, <paramref name="y1"/>), a step every 16 ms from <paramref name="ms"/> over <paramref name="overMs"/>, as a hand moves a mouse.</summary>
    public static IEnumerable<Step> Path(int ms, int overMs, int x0, int y0, int x1, int y1)
    {
        var steps = Math.Max(1, overMs / 16);
        for (var i = 1; i <= steps; i++)
        {
            var t = (double)i / steps;
            yield return new Step(ms + i * overMs / steps, Act.Move, (int)Math.Round(x0 + (x1 - x0) * t), (int)Math.Round(y0 + (y1 - y0) * t));
        }
    }

    /// <summary>Posts <paramref name="steps"/> to <paramref name="window"/> at their times from now; <paramref name="done"/> runs once the last is posted.</summary>
    public static void Play(nint window, IReadOnlyList<Step> steps, Action done)
    {
        var thread = new Thread(() =>
        {
            var start = Stopwatch.GetTimestamp();
            foreach (var step in steps)
            {
                var wait = step.Ms - (int)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                if (wait > 0)
                {
                    Thread.Sleep(wait);
                }
                Post((HWND)window, step);
            }
            done();
        }) { IsBackground = true, Name = "posted pointer" };
        thread.Start();
    }

    static void Post(HWND window, Step step)
    {
        // As Windows sends them: the client point in the low and high words, the left button's flag while it is held.
        var at = (LPARAM)(nint)((step.Y & 0xFFFF) << 16 | (step.X & 0xFFFF));
        var held = (WPARAM)MkLButton;
        _ = step.Act switch
        {
            Act.Down => PInvoke.PostMessage(window, PInvoke.WM_LBUTTONDOWN, held, at),
            Act.Move => PInvoke.PostMessage(window, PInvoke.WM_MOUSEMOVE, held, at),
            Act.Up => PInvoke.PostMessage(window, PInvoke.WM_LBUTTONUP, default, at),
            _ => PInvoke.PostMessage(window, PInvoke.WM_KEYDOWN, (WPARAM)(nuint)(uint)VIRTUAL_KEY.VK_ESCAPE, default),
        };
    }
}
