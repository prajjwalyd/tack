using Tack.Core.Geometry;
using Tack.Windows.Imaging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.WindowsAndMessaging;

namespace Tack.Board.Harness;

/// <summary>
/// Other programs' windows that lie above the harness's curtain, so a
/// picture grabbed over the curtain holds the harness's windows alone: what
/// another window covers is blacked out before the picture is kept.
/// </summary>
static unsafe class OtherWindows
{
    /// <summary>Where other programs' shown windows above <paramref name="curtain"/> cover <paramref name="area"/>, physical px on screen.</summary>
    public static List<Rect> Above(nint curtain, Rect area)
    {
        var others = new List<Rect>();
        var own = (uint)Environment.ProcessId;
        for (var w = PInvoke.GetWindow((HWND)curtain, GET_WINDOW_CMD.GW_HWNDPREV); !w.IsNull; w = PInvoke.GetWindow(w, GET_WINDOW_CMD.GW_HWNDPREV))
        {
            uint pid;
            _ = PInvoke.GetWindowThreadProcessId(w, &pid);
            if (pid == own || !PInvoke.IsWindowVisible(w) || Cloaked(w) || !PInvoke.GetWindowRect(w, out var r))
            {
                continue;
            }
            var rect = new Rect(r.left, r.top, r.right - r.left, r.bottom - r.top);
            if (rect.Intersect(area) is { } over)
            {
                others.Add(over);
            }
        }
        return others;
    }

    /// <summary>Blacks out <paramref name="others"/> in <paramref name="picture"/>, a grab of <paramref name="area"/>.</summary>
    public static void BlackOut(Picture picture, Rect area, List<Rect> others)
    {
        foreach (var other in others)
        {
            for (var y = other.Y - area.Y; y < other.Y - area.Y + other.H; y++)
            {
                var row = ((long)y * picture.Width + (other.X - area.X)) * 4;
                Array.Fill(picture.Bgra, (byte)0, (int)row, other.W * 4);
                for (var x = 0; x < other.W; x++)
                {
                    picture.Bgra[row + x * 4 + 3] = 255;
                }
            }
        }
        if (others.Count > 0)
        {
            HarnessLog.Write($"picture: blacked out {others.Count} window(s) of other programs");
        }
    }

    static bool Cloaked(HWND window)
    {
        uint cloaked;
        return PInvoke.DwmGetWindowAttribute(window, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &cloaked, sizeof(uint)).Succeeded && cloaked != 0;
    }
}
