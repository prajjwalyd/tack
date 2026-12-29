using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Prints;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Motion;
using Windows.UI;
using Windows.UI.Composition;

namespace Tack.Board.Feedback;

/// <summary>
/// A corner button's tooltip: a small label of the paper and ink the board's
/// slips have, beside the button and as far from it as from the frame. It
/// comes once the pointer has rested on the button a moment. Made the first
/// time it shows. UI thread only.
/// </summary>
/// <param name="button">The button's visual; the label moves with it.</param>
/// <param name="left">The button is in the left corner, and its label to the right of it.</param>
sealed unsafe class PaperTip(ContainerVisual button, MotionKit kit, bool left)
{
    /// <summary>How long the pointer rests first, so passing over a button shows nothing. Class D.</summary>
    const double RestMs = 400;

    const double InMs = 120;
    const double OutMs = 80;

    /// <summary>Between the label and the button, and the frame under it.</summary>
    const float Gap = 4;

    /// <summary>Room left and right of the words.</summary>
    const float Side = 8;

    SpriteVisual? _label;
    CompositionSurfaceBrush? _paper;
    CompositionDrawingSurface? _surface;
    string? _drawn;
    bool _shows;

    /// <summary>Shows <paramref name="words"/> after the rest.</summary>
    public void Show(string words, Painting painting)
    {
        var label = _label ??= Make();
        if (_drawn != words)
        {
            Draw(label, words, painting);
        }
        _shows = true;
        kit.Keyframer.Set(label, Channel.Opacity, 0);
        kit.Keyframer.Transition(label, Channel.Opacity, 1, kit.Clock.Scaled(InMs), CubicBezier.EaseOut, RestMs);
    }

    /// <summary>Takes the label away, or keeps it from coming.</summary>
    public void Hide()
    {
        if (_shows)
        {
            _shows = false;
            kit.Keyframer.Transition(_label!, Channel.Opacity, 0, kit.Clock.Scaled(OutMs), CubicBezier.EaseIn);
        }
    }

    /// <summary>The board has gone and stopped its motions: the label is not left half faded.</summary>
    public void Settle()
    {
        _shows = false;
        if (_label is { } label)
        {
            kit.Keyframer.Set(label, Channel.Opacity, 0);
        }
    }

    /// <summary>The theme changed or the devices went: it is drawn again the next time it shows.</summary>
    public void Release()
    {
        Settle();
        _drawn = null;
        _paper?.Surface = null;
        _surface?.Dispose();
        _surface = null;
    }

    SpriteVisual Make()
    {
        var compositor = button.Compositor;
        _paper = compositor.CreateSurfaceBrush();
        _paper.Stretch = CompositionStretch.Fill;
        var label = compositor.CreateSpriteVisual();
        label.Brush = _paper;
        label.Opacity = 0;
        button.Children.InsertAtTop(label);
        return label;
    }

    void Draw(SpriteVisual label, string words, Painting painting)
    {
        var style = TextStyle.Tip;
        var write = painting.Pictures.Write;
        var text = (float)Words.Measure(write, words, style);
        var (width, height) = (MathF.Ceiling(text + 2 * Side), style.LineHeight);
        using var laid = Words.Lay(write, words, style, text + 1, 1, wrap: false, centred: false);
        var surface = painting.Pictures.Draw(width, height, painting.Detail, painter =>
        {
            var ink = PaperSlip.Sheet(painter, width, height, painting.Theme);
            painter.Text(laid.Layout, Side, 0, ink);
        });
        Release();
        (_surface, _paper!.Surface, _drawn) = (surface, surface, words);
        label.Size = new Vector2(width, height);
        label.Offset = new Vector3(left ? (float)BoardCorners.Size + Gap : -Gap - width, (float)BoardCorners.Size - Gap - height, 0);
        label.Shadow = painting.Theme.IsHighContrast ? null : Shadow(label.Compositor);
    }

    /// <summary>A soft shadow just under it: the slips' baked one is for bigger papers.</summary>
    DropShadow Shadow(Compositor compositor)
    {
        var shadow = compositor.CreateDropShadow();
        shadow.Color = Color.FromArgb(255, 0, 0, 0);
        shadow.Opacity = 0.32f;
        shadow.Offset = new Vector3(0, 1, 0);
        shadow.BlurRadius = 5;
        shadow.Mask = _paper;
        return shadow;
    }
}
