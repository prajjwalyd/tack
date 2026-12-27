using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Feedback;
using Tack.Board.Motion;
using Tack.Board.Prints;
using Tack.Board.Theme;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Motion;
using Windows.UI.Composition;

namespace Tack.Board.Row;

/// <summary>
/// The empty board's card, "Take a screenshot with Win + Shift + S": a paper
/// slip pinned a little crooked in the middle of the felt, under the veil. It
/// fades and grows in a moment after the board empties, and goes when a print
/// arrives or the drop cue covers the board. It never takes the pointer. Drawn
/// the first time it shows with the devices ready, so a board with prints never
/// draws it, and again when the theme or the note paper changes.
/// </summary>
sealed unsafe class HintCard : IDisposable
{
    /// <summary>The card's centre, down from the board's top: the hidden part, half the visible board and 2.</summary>
    const double CentreY = BoardMetrics.TopHidden + BoardMetrics.BoardHeight / 2 + 2;

    const float HiddenScale = 0.97f;
    const double FadeMs = 180;
    const double GrowMs = 260;
    const double ShowDelayMs = 120;
    const float Tilt = -1;
    const string Lead = "Take a screenshot with ";
    const string Keys = "Win + Shift + S";

    readonly ContainerVisual _area;
    readonly PaperSlip _slip;
    readonly KeyboardRing _ring;
    Painting? _painting;
    string? _drawn;
    bool? _shown;

    public HintCard(Compositor compositor, ContainerVisual board, Visual veil)
    {
        _area = compositor.CreateContainerVisual();
        _area.Opacity = 0;
        _area.Scale = new Vector3(HiddenScale, HiddenScale, 1);
        _slip = new PaperSlip(compositor, pinned: true);
        _slip.Visual.RotationAngleInDegrees = Tilt;
        // On the slip, so it turns with it and shows only with it.
        _ring = new KeyboardRing(_slip.Visual, KeyboardRing.CardOutset, KeyboardRing.CardRadius);
        _area.Children.InsertAtTop(_slip.Visual);
        board.Children.InsertBelow(_area, veil);
    }

    /// <summary>The board is <paramref name="width"/> wide: the card stays in its middle.</summary>
    public void Fit(double width)
    {
        _area.Size = new Vector2((float)width, (float)(2 * CentreY));
        _area.CenterPoint = new Vector3((float)(width / 2), (float)CentreY, 0);
        Centre();
    }

    /// <summary>Takes what it draws with; a card that shows is drawn again if the theme, the note paper or the scale changed.</summary>
    public void Paint(Painting? painting)
    {
        _painting = painting ?? _painting;
        Draw();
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
        Draw();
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
        _slip.Dispose();
        _area.Dispose();
    }

    /// <summary>Draws the card if it shows and is not drawn so already.</summary>
    void Draw()
    {
        if (_shown != true || _painting is not { } painting)
        {
            return;
        }
        var theme = painting.Theme;
        var key = $"{theme.IsDark} {theme.IsHighContrast} {theme.Canvas} {theme.CanvasText} {theme.Slip} {painting.Scale}";
        if (key == _drawn)
        {
            return;
        }
        _drawn = key;
        using var words = Words.Lay(painting.Pictures.Write, Lead + Keys, TextStyle.Slip, Words.Unbounded, 1, wrap: false, centred: false);
        words.Stress(Lead.Length, Keys.Length);
        var width = Math.Ceiling(words.Measure().Width) + 2 * PaperSlip.Side;
        _slip.Draw(width, PaperSlip.OneLine, painting, (painter, ink) => painter.Text(words.Layout, PaperSlip.Side, PaperSlip.Top, ink));
        _ring.Fit(width, PaperSlip.OneLine);
        _ring.Repaint(theme);
        Centre();
    }

    void Centre()
    {
        var size = _slip.Visual.Size;
        _slip.Visual.Offset = new Vector3(MathF.Round((_area.Size.X - size.X) / 2), MathF.Round((float)CentreY - size.Y / 2), 0);
    }
}
