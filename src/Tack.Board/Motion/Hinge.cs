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
/// gathering speed. Under reduced motion it slides instead, up out of sight
/// and back, with no veil. Each move starts from wherever the board is, so a
/// reveal mid-fold turns straight back. The compositor runs it all.
/// </summary>
sealed class Hinge
{
    /// <summary>Tucked under reduced motion: its own height and the hidden part above the screen.</summary>
    const double SlidUp = -(BoardMetrics.ElementHeight + BoardMetrics.TopHidden);

    readonly Keyframer _keyframer;
    readonly Visual _stage;
    readonly Visual _board;
    readonly Visual _veil;
    double _width = BoardMetrics.MinWidth;

    /// <param name="stage">The board's parent, which carries the perspective.</param>
    /// <param name="board">The hinged board, with a Translation property.</param>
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

    /// <summary>Tucked at once, ready to come down: folded up (in perspective again), or slid up under reduced motion.</summary>
    public void Fold(bool reduced)
    {
        Aim(_width);
        _keyframer.Set(_board, Channel.Rotation, reduced ? 0 : BoardMetrics.HingeFrom);
        _keyframer.Set(_board, Channel.Y, reduced ? SlidUp : 0);
        _keyframer.Set(_veil, Channel.Opacity, reduced ? 0 : 1);
    }

    /// <summary>Down at once, with no motion: the board was made again while it was down.</summary>
    public void Down()
    {
        Aim(_width);
        _keyframer.Set(_board, Channel.Rotation, 0);
        _keyframer.Set(_board, Channel.Y, 0);
        _keyframer.Set(_veil, Channel.Opacity, 0);
    }

    public void Open(MotionClock clock, bool reduced)
    {
        if (reduced)
        {
            _keyframer.Set(_board, Channel.Rotation, 0);
            _keyframer.Set(_veil, Channel.Opacity, 0);
            _keyframer.Transition(_board, Channel.Y, 0, clock.Scaled(BoardMetrics.ReducedRevealMs), CubicBezier.EaseOut);
            return;
        }
        _keyframer.Set(_board, Channel.Y, 0);
        var ms = clock.Scaled(Spring.Reveal.Ms);
        _keyframer.Transition(_board, Channel.Rotation, 0, ms, Spring.Reveal.Easing);
        _keyframer.Transition(_veil, Channel.Opacity, 0, ms, Spring.Reveal.Easing);
    }

    /// <summary>Folds up (or slides up); <paramref name="folded"/> runs once it is up, unless a reveal turns it back first.</summary>
    public void Close(MotionClock clock, bool reduced, Action folded)
    {
        if (reduced)
        {
            _keyframer.Transition(_board, Channel.Y, SlidUp, clock.Scaled(BoardMetrics.ReducedTuckMs), CubicBezier.EaseIn, done: folded);
            return;
        }
        var ms = clock.Scaled(BoardMetrics.TuckMs);
        _keyframer.Transition(_board, Channel.Rotation, BoardMetrics.HingeFrom, ms, CubicBezier.Tuck, done: folded);
        _keyframer.Transition(_veil, Channel.Opacity, 1, ms, CubicBezier.Tuck);
    }
}
