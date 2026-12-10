using Tack.Board.Row;

namespace Tack.Board;

/// <summary>
/// Lays the board out after a change, as the XAML board's row: the row's
/// places and the board's width, the frame and its regions, the prints
/// gliding and the cork sliding while the board is down with full motion,
/// the scroller following, the prints near the view given their visuals (all
/// drawn again on a monitor of another scale), and the empty board's card
/// shown or hidden (it steps aside while the drop cue covers the board). UI thread only.
/// </summary>
sealed class BoardLayout(BoardContext board, BoardLifecycle life, BoardPaint paint, RowScroller scroller)
{
    bool _covered;

    /// <summary>The drop cue covers the board, or no longer does.</summary>
    public bool Covered
    {
        get => _covered;
        set
        {
            _covered = value;
            Hint();
        }
    }

    /// <summary>The drop cue covers the board (<paramref name="on"/>), or no longer does, and whether something was dropped.</summary>
    public void Cover(bool on, bool dropped)
    {
        if (on || !dropped)
        {
            Covered = on;
            return;
        }
        // The empty board's card comes back if nothing arrived after all.
        board.Timers.Later(Core.Pinboard.Motion.MotionClock.Fixed(1000, "after a drop that pinned nothing"), () => Covered = false);
    }

    /// <summary>Lays the board out, gliding if <paramref name="glide"/>; with no frame, only the row.</summary>
    public void Lay(bool glide)
    {
        if (board.Frame is { } frame)
        {
            Lay(frame, glide);
        }
        else
        {
            board.Row.Layout(life.Place?.LogicalWidth ?? 0);
        }
    }

    /// <summary>
    /// Lays the row and <paramref name="frame"/> out; the app hears where the
    /// board takes the pointer. On a monitor of another scale everything is
    /// drawn again at its pixels, as XAML drew again at a new scale.
    /// </summary>
    public void Lay(BoardFrame frame, bool glide)
    {
        var animate = glide && board.Revealed && !board.Reduced;
        var place = life.Place ?? frame.Place;
        var rescaled = place.Scale != frame.Place.Scale;
        board.Row.Layout(place.LogicalWidth);
        frame.Layout(board.Row, place, animate ? board.Clock.LayoutMs : null);
        if (rescaled)
        {
            paint.Paint(frame, life.OnScreen);
            frame.PaintCards(paint.Painting());
        }
        scroller.Relayout(animate);
        board.Input.Laid(frame);
        if (life.OnScreen)
        {
            frame.Views.Wake(board.Row, PrintViews.AheadShare, paint.Theme(), paint.Painting());
        }
        Hint();
    }

    /// <summary>The empty board's card: shown on an empty board the cue does not cover, easing while the board is down.</summary>
    public void Hint()
    {
        if (board.Frame is { } frame)
        {
            frame.Hint.Show(board.Row.Items.Count == 0 && !_covered, board.Revealed && life.OnScreen, frame.Keyframer, board.Clock);
            frame.Broom.Show(board.Row.UnkeptCount);
        }
    }
}
