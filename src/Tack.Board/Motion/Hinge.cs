using System.Numerics;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Motion;
using Windows.UI.Composition;

namespace Tack.Board.Motion;

/// <summary>
/// The board hangs from the screen edge on a hinge, as the XAML board does.
/// Tucked, it is folded up under the edge (-88 degrees about (50%, 24) in
/// perspective, its unlit veil shown); it swings down on the reveal spring,
/// overshooting flat by a few degrees as the veil lifts, and folds back up
/// gathering speed. With the Slide setting it never turns: it slides
/// straight down from above the edge on the row's own spring and back up,
/// with no veil; under reduced motion it slides too, plainly and shortly,
/// whatever the setting. Each move starts from wherever the board is, so a
/// reveal mid-fold turns straight back. The compositor runs it all.
/// </summary>
sealed class Hinge
{
    /// <summary>Slid up out of sight: its own height and the hidden part above the screen.</summary>
    const double SlidUp = -(BoardMetrics.ElementHeight + BoardMetrics.TopHidden);

    readonly Keyframer _keyframer;
    readonly Visual _stage;
    readonly Visual _board;
    readonly Visual _veil;
    double _width = BoardMetrics.MinWidth;

    /// <param name="stage">The board's parent, which carries the perspective.</param>
    /// <param name="board">The hinged board.</param>
    /// <param name="veil">The unlit veil over the board.</param>
    public Hinge(Keyframer keyframer, Visual stage, Visual board, Visual veil)
    {
        (_keyframer, _stage, _board, _veil) = (keyframer, stage, board, veil);
        _board.RotationAxis = Vector3.UnitX;
        Aim(BoardMetrics.MinWidth);
    }

    /// <summary>
    /// For a board <paramref name="width"/> wide: it turns about its top edge's
    /// middle at the screen edge, seen from in front of that point.
    /// </summary>
    public void Aim(double width)
    {
        _width = width;
        var middle = (float)(width / 2);
        _board.CenterPoint = new Vector3(middle, (float)BoardMetrics.TopHidden, 0);
        // The stage's own origin is the screen edge at the board's left, so the hinge is at (middle, 0) on it.
        var perspective = Matrix4x4.Identity;
        perspective.M34 = (float)(-1 / BoardMetrics.Perspective);
        var hinge = new Vector3(middle, 0, 0);
        _stage.TransformMatrix = Matrix4x4.CreateTranslation(-hinge) * perspective * Matrix4x4.CreateTranslation(hinge);
    }

    /// <summary>
    /// Hidden, the board lies flat on a flat stage: turned in perspective, it
    /// makes the compositor keep buffers to draw it into, which a hidden board
    /// does not need. It is folded again before it is seen.
    /// </summary>
    public void Flatten()
    {
        _stage.TransformMatrix = Matrix4x4.Identity;
        _keyframer.Set(_board, Channel.Rotation, 0);
    }

    /// <summary>Tucked at once, ready to come down <paramref name="way"/>: folded up (in perspective again), or slid up.</summary>
    public void Fold(RevealWay way)
    {
        Aim(_width);
        var swings = way == RevealWay.Swing;
        _keyframer.Set(_board, Channel.Rotation, swings ? BoardMetrics.HingeFrom : 0);
        _keyframer.Set(_board, Channel.Y, swings ? 0 : SlidUp);
        _keyframer.Set(_veil, Channel.Opacity, swings ? 1 : 0);
    }

    /// <summary>Down at once, with no motion: the board was made again while it was down.</summary>
    public void Down()
    {
        Aim(_width);
        _keyframer.Set(_board, Channel.Rotation, 0);
        _keyframer.Set(_board, Channel.Y, 0);
        _keyframer.Set(_veil, Channel.Opacity, 0);
    }

    /// <summary>Swings down, or slides down, <paramref name="way"/>.</summary>
    public void Open(MotionClock clock, RevealWay way)
    {
        if (way != RevealWay.Swing)
        {
            _keyframer.Set(_board, Channel.Rotation, 0);
            _keyframer.Set(_veil, Channel.Opacity, 0);
            var slides = way == RevealWay.Slide;
            Easing easing = slides ? Spring.Slide.Easing : CubicBezier.EaseOut;
            _keyframer.Transition(_board, Channel.Y, 0, clock.Scaled(slides ? Spring.Slide.Ms : BoardMetrics.ReducedRevealMs), easing);
            return;
        }
        _keyframer.Set(_board, Channel.Y, 0);
        var swing = clock.Scaled(Spring.Reveal.Ms);
        _keyframer.Transition(_board, Channel.Rotation, 0, swing, Spring.Reveal.Easing);
        _keyframer.Transition(_veil, Channel.Opacity, 0, swing, Spring.Reveal.Easing);
    }

    /// <summary>Folds up, or slides up, <paramref name="way"/>; <paramref name="folded"/> runs once it is up, unless a reveal turns it back first.</summary>
    public void Close(MotionClock clock, RevealWay way, Action folded)
    {
        if (way != RevealWay.Swing)
        {
            var ms = way == RevealWay.Slide ? BoardMetrics.TuckMs : BoardMetrics.ReducedTuckMs;
            _keyframer.Transition(_board, Channel.Y, SlidUp, clock.Scaled(ms), CubicBezier.EaseIn, done: folded);
            return;
        }
        var fold = clock.Scaled(BoardMetrics.TuckMs);
        _keyframer.Transition(_board, Channel.Rotation, BoardMetrics.HingeFrom, fold, CubicBezier.Tuck, done: folded);
        _keyframer.Transition(_veil, Channel.Opacity, 1, fold, CubicBezier.Tuck);
    }
}
