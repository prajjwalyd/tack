using Tack.Core.Geometry;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace Tack.Board.Hosting;

/// <summary>
/// Where the board's input window takes the pointer, as its window region:
/// the board and its lift margin, the tip while it shows, and fresh from the
/// edge the way from there to the board (<see cref="BoardPlace.Approach"/>)
/// until the pointer reaches the board or presses beside it. Physical px,
/// relative to the window. Windows is asked to say once when the pointer
/// leaves it (<c>WM_MOUSELEAVE</c>): on the pointer's first move there, and
/// again whenever the window shows or the region changes, so a pointer that
/// never moved over it is heard too (at once, if it is not on it now). Nothing
/// is asked while the pointer rests. UI thread only.
/// </summary>
sealed unsafe class InputRegion(nint window)
{
    Rect _board;
    Rect? _tip;
    Rect? _approach;

    /// <summary>Windows will say when the pointer leaves.</summary>
    public bool Tracking { get; private set; }

    /// <summary>Whether a point is on the board itself or the tip.</summary>
    public bool OnBoard(int x, int y) => _board.Contains(x, y) || _tip?.Contains(x, y) == true;

    /// <summary>Whether a point is on the way from the edge, beside the board.</summary>
    public bool Beside(int x, int y) => _approach?.Contains(x, y) == true && !OnBoard(x, y);

    /// <summary>The board (and the tip, if given) take the pointer.</summary>
    public void Set(Rect board, Rect? tip)
    {
        if (board == _board && tip == _tip)
        {
            return;
        }
        (_board, _tip) = (board, tip);
        Apply();
        Track();
    }

    /// <summary>The way from the edge takes the pointer too, or, null, no longer.</summary>
    public void Approach(Rect? way)
    {
        if (way != _approach)
        {
            _approach = way;
            Apply();
            Track();
        }
    }

    /// <summary>Asks Windows to say when the pointer leaves the region, if the window shows.</summary>
    public void Track()
    {
        if (!PInvoke.IsWindowVisible((HWND)window))
        {
            return;
        }
        var track = new TRACKMOUSEEVENT { cbSize = (uint)sizeof(TRACKMOUSEEVENT), dwFlags = TRACKMOUSEEVENT_FLAGS.TME_LEAVE, hwndTrack = (HWND)window };
        Tracking = PInvoke.TrackMouseEvent(ref track);
    }

    /// <summary>Windows said the pointer left, or the window was hidden: asked again on the next move.</summary>
    public void Untrack() => Tracking = false;

    /// <summary>Gives the window the region as it stands; nothing takes the pointer until the board has a place.</summary>
    public void Apply()
    {
        var region = PInvoke.CreateRectRgn(_board.X, _board.Y, _board.X + _board.W, _board.Y + _board.H);
        foreach (var more in (ReadOnlySpan<Rect?>)[_tip, _approach])
        {
            if (more is { } r)
            {
                var extra = PInvoke.CreateRectRgn(r.X, r.Y, r.X + r.W, r.Y + r.H);
                PInvoke.CombineRgn(region, region, extra, RGN_COMBINE_MODE.RGN_OR);
                PInvoke.DeleteObject(extra);
            }
        }
        // The window owns the region from here on.
        PInvoke.SetWindowRgn((HWND)window, region, false);
    }
}
