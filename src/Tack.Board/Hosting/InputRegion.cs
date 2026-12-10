using Tack.Core.Geometry;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace Tack.Board.Hosting;

/// <summary>
/// Where the board's input window takes the pointer, as its window region:
/// the board and its lift margin, the tip while it shows, and fresh from the
/// edge the way from there to the board (<see cref="BoardPlace.Approach"/>)
/// until the pointer reaches the board or presses beside it. Physical px,
/// relative to the window. UI thread only.
/// </summary>
sealed class InputRegion(nint window)
{
    Rect _board;
    Rect? _tip;
    Rect? _approach;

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
    }

    /// <summary>The way from the edge takes the pointer too, or, null, no longer.</summary>
    public void Approach(Rect? way)
    {
        if (way != _approach)
        {
            _approach = way;
            Apply();
        }
    }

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
