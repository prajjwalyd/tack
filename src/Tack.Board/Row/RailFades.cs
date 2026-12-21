using System.Numerics;
using Tack.Board.Chrome;
using Tack.Board.Scene;
using Tack.Core.Diagnostics;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Motion;
using Windows.UI;
using Windows.UI.Composition;

namespace Tack.Board.Row;

/// <summary>
/// The rail's edges while the row overflows: the rail is clipped at the
/// board's sides (never at its foot, so a falling print shows in the
/// overhang), and each side where more prints wait fades out over 44 px.
/// While the board glides to a new width the rail is clipped too, at the
/// sides the board is drawn at, so nothing shows past its edge.
/// A fade is the board itself laid back over the prints: a strip just above
/// the rail shows a picture of the cork under it, through a gradient, so the
/// prints melt into the felt and frame at that side. The pictures are small
/// and only change with the cork, never as the prints move or the board
/// swings. When the row fits there is no clip and no strip. Should the
/// compositor refuse the pictures, the rail is only clipped, with no fades.
/// Ported from the XAML board with its right-edge fix: off is a clear strip.
/// </summary>
sealed class RailFades
{
    /// <summary>How far in from a side the fade reaches, px.</summary>
    const double FadePx = 44;

    /// <summary>How long a fade takes to come or go, ms at Slow. Class A.</summary>
    const double FadeMs = 180;

    readonly MotionClock _clock;
    readonly Compositor _compositor;
    readonly Visual _rail;
    readonly Visual _cork;
    readonly ContainerVisual _strips;
    readonly CompositionEasingFunction _ease;
    readonly RectangleClip _clip;
    Strip? _left;
    Strip? _right;
    bool _clipOnly;
    bool _on;
    bool _gliding;
    ScrollEdges _edges;
    double _width;

    /// <summary>One side's fade: a sprite showing the cork beside it through a gradient whose inner stop slides in.</summary>
    sealed record Strip(SpriteVisual Sprite, CompositionVisualSurface Surface, CompositionColorGradientStop Inner);

    /// <param name="scene">The board's tree: its rail is clipped, its cork pictured, and the strips hung in its strips layer.</param>
    public RailFades(BoardScene scene, MotionClock clock)
    {
        _clock = clock;
        _rail = scene.Rail;
        _cork = scene.Cork;
        _compositor = _rail.Compositor;
        _ease = _compositor.CreateCubicBezierEasingFunction(new Vector2(0.25f, 0.1f), new Vector2(0.25f, 1));
        _strips = _compositor.CreateContainerVisual();
        _strips.IsVisible = false;
        // Just above the rail: under the veil, turning with the board.
        scene.Strips.Children.InsertAtTop(_strips);
        // At the board's sides as it is drawn: the rail's own visual can still have an older layout's size.
        _clip = _compositor.CreateRectangleClip(0, 0, 0, (float)BoardMetrics.RailHeight);
        scene.Chrome.Width.Sides(_clip);
    }

    /// <summary>The board glides to a new width, or has settled at it: the rail is clipped at its drawn sides meanwhile.</summary>
    public void Glide(bool on)
    {
        _gliding = on;
        Clip();
    }

    /// <summary>
    /// The board is <paramref name="width"/> wide and the row overflows or
    /// not, with more to see on these <paramref name="edges"/>; a side going
    /// off fades out <paramref name="offInMs"/> from now, as a glide reaches
    /// its end. The width is the board's own, never the rail's layout size:
    /// that lags a layout behind, and the strips kept a narrower board's place.
    /// </summary>
    public void Follow(double width, bool overflows, ScrollEdges edges, double offInMs = 0)
    {
        if (width != _width)
        {
            Resize(width);
        }
        if (overflows != _on)
        {
            _on = overflows;
            Switch(overflows);
        }
        if (!_on || _left is null || _right is null || edges == _edges)
        {
            return;
        }
        _edges = edges;
        Fade(_left, edges.Left, offInMs);
        Fade(_right, edges.Right, offInMs);
    }

    /// <summary>On: the rail is clipped and the strips show, their fades starting from nothing. Off: neither.</summary>
    void Switch(bool on)
    {
        Clip();
        if (on && !Strips())
        {
            return;
        }
        _edges = default;
        foreach (var strip in new[] { _left, _right })
        {
            if (strip is not null)
            {
                strip.Inner.StopAnimation(nameof(CompositionColorGradientStop.Offset));
                strip.Sprite.StopAnimation(nameof(Visual.Opacity));
                strip.Inner.Offset = 0;
                strip.Sprite.Opacity = 0;
                strip.Surface.SourceVisual = on ? _cork : null;
            }
        }
        _strips.IsVisible = on;
    }

    void Clip() => _rail.Clip = _on || _gliding ? _clip : null;

    /// <summary>The two strips, made the first time the row overflows. False if they cannot be.</summary>
    bool Strips()
    {
        if (_clipOnly)
        {
            return false;
        }
        if (_left is not null)
        {
            return true;
        }
        try
        {
            _left = NewStrip(Vector2.Zero, Vector2.UnitX);
            _right = NewStrip(Vector2.UnitX, Vector2.Zero);
            Resize(_width);
            return true;
        }
        catch (Exception e)
        {
            DevTrace.Write($"board: no edge fades, only a clip: {e.Message}");
            (_left, _right, _clipOnly) = (null, null, true);
            _strips.Children.RemoveAll();
            return false;
        }
    }

    /// <summary>
    /// A strip whose cork shows fully at <paramref name="outer"/> (its side of
    /// the board, as a fraction of the strip) and fades towards
    /// <paramref name="inner"/>. The gradient runs from the outer edge, so
    /// both sides' stops count from 0 there. Off, the strip is clear and its
    /// inner stop rests on the outer one: no fade until it slides in.
    /// </summary>
    Strip NewStrip(Vector2 outer, Vector2 inner)
    {
        var surface = _compositor.CreateVisualSurface();
        var picture = _compositor.CreateSurfaceBrush(surface);
        picture.Stretch = CompositionStretch.Fill;
        var innerStop = _compositor.CreateColorGradientStop(0, Color.FromArgb(0, 255, 255, 255));
        var gradient = Gradients.Linear(_compositor, outer, inner);
        gradient.ColorStops.Add(_compositor.CreateColorGradientStop(0, Color.FromArgb(255, 255, 255, 255)));
        gradient.ColorStops.Add(innerStop);
        var masked = _compositor.CreateMaskBrush();
        masked.Source = picture;
        masked.Mask = gradient;
        var sprite = _compositor.CreateSpriteVisual();
        sprite.Brush = masked;
        sprite.Opacity = 0;
        _strips.Children.InsertAtTop(sprite);
        return new Strip(sprite, surface, innerStop);
    }

    void Resize(double width)
    {
        if (width <= 0)
        {
            return;
        }
        _width = width;
        var size = new Vector2((float)Math.Min(FadePx, width / 2), (float)BoardMetrics.BoardHeight);
        // The rail's top is this far down the cork: the strips show the cork beside the visible rail.
        var top = (float)BoardMetrics.TopHidden;
        foreach (var (strip, x) in new[] { (_left, 0f), (_right, (float)width - size.X) })
        {
            if (strip is null)
            {
                continue;
            }
            strip.Sprite.Size = size;
            strip.Sprite.Offset = new Vector3(x, 0, 0);
            strip.Surface.SourceOffset = new Vector2(x, top);
            strip.Surface.SourceSize = size;
        }
    }

    /// <summary>
    /// Slides the strip's inner stop in (or back out, after <paramref name="offInMs"/>)
    /// and shows (or clears) the strip with it: off is a clear strip, never
    /// two stops that share an offset. The compositor waits out the delay.
    /// </summary>
    void Fade(Strip strip, bool on, double offInMs)
    {
        var animation = _compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(1, on ? 1 : 0, _ease);
        animation.Duration = TimeSpan.FromMilliseconds(Math.Max(1, _clock.Scaled(FadeMs)));
        if (!on && offInMs > 0)
        {
            animation.DelayTime = TimeSpan.FromMilliseconds(offInMs);
        }
        strip.Inner.StartAnimation(nameof(CompositionColorGradientStop.Offset), animation);
        strip.Sprite.StartAnimation(nameof(Visual.Opacity), animation);
    }
}
