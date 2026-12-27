using Tack.Core.Geometry;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Motion;

namespace Tack.Board.Feedback;

/// <summary>
/// The one-time tip after the first flight: a paper slip out from under the
/// board's bottom edge (<see cref="TipLook"/>). It slides out (fades in under
/// reduced motion). The app hears where it is, so it keeps the board down to
/// read it, and the board takes the pointer over it too, so its close button
/// takes clicks. It goes when closed, or at once on a tuck. UI thread only.
/// </summary>
sealed class TipSlip(BoardContext board)
{
    TipLook? _look;
    (double X, double Y) _at;
    bool _over;
    bool _focused;

    /// <summary>Where the slip takes the pointer, physical px relative to the window, while it shows.</summary>
    public Rect? Area { get; private set; }

    /// <summary>The slip shows.</summary>
    public bool Shows => _look is not null;

    /// <summary>How far down the window the slip's foot is at rest, logical px, while it shows: a notice comes out from under it.</summary>
    public double? Foot => _look is null ? null : _at.Y + _look.Height;

    /// <summary>The close button's disc at rest, logical px on the window, while the slip shows.</summary>
    public LogicalRect? CloseRect => _look is null ? null
        : new LogicalRect(_at.X + TipLook.CloseHit.X + 3, _at.Y + TipLook.CloseHit.Y + 3, BoardHits.ButtonSize, BoardHits.ButtonSize);

    /// <summary>The slip came or went: where the board takes the pointer changed.</summary>
    public event Action? Moved;

    /// <summary>Shows the tip, unless it shows already, the board is up or cannot draw it yet.</summary>
    public void Show()
    {
        if (_look is not null || !board.Revealed || board.Frame is not { } frame || board.Painting() is not { } painting)
        {
            return;
        }
        var look = new TipLook(frame.Compositor, painting);
        _at = ((frame.Place.LogicalWidth - TipLook.Width) / 2, BoardMetrics.BoardHeight - PaperSlip.Tucked);
        frame.Keyframer.Place(look.Visual, _at.X, _at.Y);
        frame.Scene.Under.Children.InsertAtTop(look.Visual);
        _look = look;
        Area = RectAt(look.Height, frame.Place.Scale);
        board.Actions.SetTip(Area);
        Moved?.Invoke();
        frame.Keyframer.Play(SlipMotions.In(board.Clock, look.Height, board.Reduced).Sample(), look.Visual);
    }

    /// <summary>Whether the point (logical px on the window) is on the slip's close button.</summary>
    public bool OnClose(double x, double y)
    {
        var (cx, cy, size) = TipLook.CloseHit;
        return _look is not null && x >= _at.X + cx && x < _at.X + cx + size && y >= _at.Y + cy && y < _at.Y + cy + size;
    }

    /// <summary>The pointer is over the close button, or not.</summary>
    public void Hover(bool over)
    {
        if (_look is { } look && over != _over)
        {
            _over = over;
            look.Over(over || _focused);
        }
    }

    /// <summary>The keyboard is on the close button, ringed and lit as under the pointer, or not.</summary>
    public void SetFocused(bool on)
    {
        _focused = on;
        if (_look is { } look && board.Painting() is { } painting)
        {
            look.Ring.Show(on, painting.Theme);
            look.Over(on || _over);
        }
    }

    /// <summary>The close button: the slip slides back, and the app hears it is gone.</summary>
    public void Close()
    {
        if (_look is not { } look || board.Keyframer is not { } keyframer)
        {
            return;
        }
        Forget();
        var motion = SlipMotions.Out(board.Clock, look.Height, board.Reduced);
        keyframer.Play(motion.Sample(), look.Visual, () =>
        {
            look.Visual.Parent?.Children.Remove(look.Visual);
            look.Dispose();
        });
    }

    /// <summary>The board tucks: the tip goes at once.</summary>
    public void Drop()
    {
        if (_look is { } look)
        {
            Forget();
            look.Visual.Parent?.Children.Remove(look.Visual);
            look.Dispose();
        }
    }

    void Forget()
    {
        (_look, _over, _focused, Area) = (null, false, false, null);
        board.Actions.SetTip(null);
        Moved?.Invoke();
    }

    /// <summary>Where the slip is at rest, physical px.</summary>
    Rect RectAt(double height, double scale)
    {
        int Px(double v) => (int)Math.Round(v * scale, MidpointRounding.AwayFromZero);
        var (left, top) = (Px(_at.X), Px(_at.Y));
        return new Rect(left, top, Px(_at.X + TipLook.Width) - left, Px(_at.Y + height) - top);
    }
}
