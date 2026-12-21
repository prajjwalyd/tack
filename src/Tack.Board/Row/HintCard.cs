using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Motion;
using Tack.Board.Prints;
using Tack.Board.Theme;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Look;
using Tack.Core.Pinboard.Motion;
using Windows.UI.Composition;

namespace Tack.Board.Row;

/// <summary>
/// The empty board's index card, "Take a screenshot · Win + Shift + S", as
/// the XAML board's: pinned a little crooked in the middle of the felt, under
/// the veil. It fades and grows in a moment after the board empties, and
/// goes when a print arrives or the drop cue covers the board. It never takes
/// the pointer. Drawn once the devices are ready, again when the theme changes.
/// </summary>
sealed unsafe class HintCard : IDisposable
{
    /// <summary>The card's centre, down from the board's top: the hidden part, half the visible board and 2.</summary>
    const double CentreY = BoardMetrics.TopHidden + BoardMetrics.BoardHeight / 2 + 2;

    const float HiddenScale = 0.97f;
    const double FadeMs = 180;
    const double GrowMs = 260;
    const double ShowDelayMs = 120;
    const string Lead = "Take a screenshot";
    const string Keys = "Win + Shift + S";
    const float Dot = 7;

    static readonly TextStyle Type = new("Segoe UI Variable Text", 13, 400, 18, 0.104f);
    static readonly TextStyle Strong = Type with { Weight = 600 };

    /// <summary>The card's plain sage pin, as the XAML board's ellipse: its head and its edge.</summary>
    static readonly Rgba SagePin = new(0x2f, 0x6d, 0xf6, 1);
    static readonly Rgba SageShade = new(0x16, 0x3c, 0x9e, 1);

    /// <summary>The ring's hairline lies 6 px out, a step further than a print's, so it clears the card's shadow.</summary>
    const double RingOutset = 6;

    readonly ContainerVisual _area;
    readonly SpriteVisual _card;
    readonly KeyboardRing _ring;
    readonly CompositionSurfaceBrush _brush;
    CompositionDrawingSurface? _surface;
    string? _drawn;
    bool? _shown;

    public HintCard(Compositor compositor, ContainerVisual board, Visual veil)
    {
        _area = compositor.CreateContainerVisual();
        _area.Opacity = 0;
        _area.Scale = new Vector3(HiddenScale, HiddenScale, 1);
        _brush = compositor.CreateSurfaceBrush();
        _brush.Stretch = CompositionStretch.Fill;
        _card = compositor.CreateSpriteVisual();
        _card.Brush = _brush;
        _card.RotationAngleInDegrees = -1;
        // On the card, so it turns with it and shows only with it.
        _ring = new KeyboardRing(_card, RingOutset, KeyboardRing.CardRadius);
        _area.Children.InsertAtTop(_card);
        board.Children.InsertBelow(_area, veil);
    }

    /// <summary>The board is <paramref name="width"/> wide: the card stays in its middle.</summary>
    public void Fit(double width)
    {
        _area.Size = new Vector2((float)width, (float)(2 * CentreY));
        _area.CenterPoint = new Vector3((float)(width / 2), (float)CentreY, 0);
        Centre();
    }

    /// <summary>Draws the card in <paramref name="painting"/>'s theme, unless it is drawn so already.</summary>
    public void Paint(Painting? painting)
    {
        if (painting is null)
        {
            return;
        }
        var theme = painting.Theme;
        var key = $"{theme.IsDark} {theme.IsHighContrast} {theme.Canvas} {theme.CanvasText} {painting.Scale}";
        if (key == _drawn)
        {
            return;
        }
        _drawn = key;
        var write = painting.Pictures.Write;
        var (lead, keys) = ((float)Words.Measure(write, Lead, Type), (float)Words.Measure(write, Keys, Strong));
        var dot = (float)Words.Measure(write, "·", Type);
        var (w, h) = (MathF.Ceiling(20 + lead + Dot + dot + Dot + keys + 20), 15f + 18 + 14);
        using var leadWords = Words.Lay(write, Lead, Type, lead + 1, 1, wrap: false, centred: false);
        using var dotWords = Words.Lay(write, "·", Type, dot + 1, 1, wrap: false, centred: false);
        using var keyWords = Words.Lay(write, Keys, Strong, keys + 1, 1, wrap: false, centred: false);
        var contrast = theme.IsHighContrast;
        var soft = contrast ? theme.CanvasText : new Rgba(44, 34, 24, 0.62);
        var strong = contrast ? theme.CanvasText : new Rgba(44, 34, 24, 0.82);
        _surface?.Dispose();
        _surface = painting.Pictures.Draw(w, h, painting.Scale, painter =>
        {
            var card = new RectF(0, 0, w, h);
            painter.Fill(card, 2, contrast ? theme.Canvas : (theme.IsDark ? new Rgb(0xe9, 0xe6, 0xdf) : new Rgb(0xfb, 0xfa, 0xf7)).At(1));
            if (contrast)
            {
                painter.Outline(card, 2, 1, theme.CanvasText);
            }
            painter.Text(leadWords.Layout, 20, 15, soft);
            painter.Text(dotWords.Layout, 20 + lead + Dot, 15, soft.Times(0.55));
            painter.Text(keyWords.Layout, 20 + lead + Dot + dot + Dot, 15, strong);
            var pin = (float)BoardMetrics.PinSize;
            var head = new RectF((w - pin) / 2, 8.25f - pin / 2, pin, pin);
            painter.Fill(head, pin / 2, SagePin);
            painter.Outline(head, pin / 2, 1, SageShade);
        });
        _brush.Surface = _surface;
        _card.Size = new Vector2(w, h);
        _card.CenterPoint = new Vector3(w / 2, h / 2, 0);
        _ring.Fit(w, h);
        _ring.Repaint(theme);
        Centre();
    }

    /// <summary>The keyboard's focus ring around the card: the empty board's focus, while the keyboard drives.</summary>
    public void SetRinged(bool on, BoardTheme theme) => _ring.Show(on, theme);

    /// <summary>Shows the card on an empty board, or hides it, easing while the board is down, at once otherwise.</summary>
    public void Show(bool on, bool animate, Keyframer keyframer, MotionClock clock)
    {
        if (_shown == on)
        {
            return;
        }
        _shown = on;
        var (opacity, scale) = on ? (1.0, 1.0) : (0.0, HiddenScale);
        if (!animate)
        {
            keyframer.Set(_area, Channel.Opacity, opacity);
            keyframer.Set(_area, Channel.Scale, scale);
            return;
        }
        var delay = on ? clock.Scaled(ShowDelayMs) : 0;
        keyframer.Transition(_area, Channel.Opacity, opacity, clock.Scaled(FadeMs), CubicBezier.Ease, delay);
        keyframer.Transition(_area, Channel.Scale, scale, clock.Scaled(GrowMs), CubicBezier.QuickOut, delay);
    }

    /// <summary>A transition cut short by a tuck stopped where it was: the card is put where it was going.</summary>
    public void Settle(Keyframer keyframer)
    {
        if (_shown is { } on)
        {
            keyframer.Set(_area, Channel.Opacity, on ? 1 : 0);
            keyframer.Set(_area, Channel.Scale, on ? 1 : HiddenScale);
        }
    }

    public void Dispose()
    {
        _surface?.Dispose();
        _area.Dispose();
    }

    void Centre() => _card.Offset = new Vector3(MathF.Round((_area.Size.X - _card.Size.X) / 2), MathF.Round((float)CentreY - _card.Size.Y / 2), 0);
}
