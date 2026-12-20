using Tack.Core.Geometry;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Board.Harness;

/// <summary>
/// Other programs' windows that lie above the harness's curtain over an area
/// of the screen: whatever a grab of that area would catch besides the
/// harness's own windows (another Tack's board or edge strip, another app).
/// They are blacked out of a still before it is kept.
/// </summary>
static unsafe class ForeignWindows
{
    /// <summary>Each visible window of another process above <paramref name="curtain"/> that overlaps <paramref name="area"/>, physical px on screen, and who it is, for the log.</summary>
    public static List<(Rect Rect, string Who)> Over(nint curtain, Rect area)
    {
        var found = new List<(Rect, string)>();
        var own = (uint)Environment.ProcessId;
        var name = stackalloc char[128];
        for (var w = PInvoke.GetWindow((HWND)curtain, GET_WINDOW_CMD.GW_HWNDPREV); !w.IsNull; w = PInvoke.GetWindow(w, GET_WINDOW_CMD.GW_HWNDPREV))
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
                found.Add((rect, $"process {pid}, {new string(name, 0, length)}, {rect}"));
            }
        }
        return found;
    }

    /// <summary>Blacks out of <paramref name="picture"/>, a grab of <paramref name="area"/>, every pixel <paramref name="rects"/> cover.</summary>
    public static void BlackOut(Tack.Windows.Imaging.Picture picture, Rect area, IEnumerable<Rect> rects)
    {
        foreach (var rect in rects)
        {
            var (left, top) = (Math.Max(0, rect.X - area.X), Math.Max(0, rect.Y - area.Y));
            var (right, bottom) = (Math.Min(picture.Width, rect.X + rect.W - area.X), Math.Min(picture.Height, rect.Y + rect.H - area.Y));
            for (var y = top; y < bottom; y++)
            {
                for (var x = left; x < right; x++)
                {
                    var at = (y * picture.Width + x) * 4;
                    (picture.Bgra[at], picture.Bgra[at + 1], picture.Bgra[at + 2], picture.Bgra[at + 3]) = (0, 0, 0, 255);
                }
            }
        }
    }

    /// <summary>Shown but not drawn (on another desktop, or suspended): nothing of it is on screen.</summary>
    static bool Cloaked(HWND window)
    {
        uint cloaked = 0;
        return PInvoke.DwmGetWindowAttribute(window, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &cloaked, sizeof(uint)).Succeeded && cloaked != 0;
    }
}
