using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Prints;
using Tack.Board.Theme;
using Tack.Core.Geometry;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Look;
using Windows.UI.Composition;

namespace Tack.Board.Feedback;

/// <summary>
/// A notice as a small paper slip pinned under the board, a sibling of the
/// tip's: the tip's paper and dark ink (from the note paper), one line of
/// the board's own type, a sage pin at its top and the tip's rest shadow
/// under it, flat paper otherwise. After a clear it carries Undo
/// (<see cref="UndoLook"/>) beside the words, and a thin line in Undo's
/// felt ink along its foot that shrinks to its left while Undo is offered.
/// Plain system colours with an outline and no shadow under high contrast.
/// It hangs in the overlay, so it never turns with the board. Drawn for
/// each notice. UI thread only.
/// </summary>
sealed unsafe class NoticeLook : IDisposable
{
    /// <summary>The slip's pin, down from its top: it grows in about it.</summary>
    public const double PinY = 9;

    /// <summary>The words' line, down from the slip's top: under the pin's head.</summary>
    const float Top = 16;

    const float Below = 10;
    const float Height = Top + UndoLook.Height + Below;
    const float Padding = 16;
    const float Gap = 10;
    const float MinWidth = 96;
    const float MaxWidth = 420;
    const float Margin = 16;
    const float LineInset = 12;
    const float LineHeight = 2;

    /// <summary>The slip's words: Segoe UI Variable, on Undo's 24 px line, capitals centred on it.</summary>
    public static TextStyle Type { get; } = new("Segoe UI Variable Text", 12.5f, 400, UndoLook.Height, 0.1f, 0.69f);

    readonly Motion.Keyframer _keyframer;
    readonly CompositionSurfaceBrush _paper;
    readonly NineGridShadow _shadow;
    readonly PinVisual _pin;
    readonly CompositionColorBrush _lineBrush;
    CompositionDrawingSurface? _surface;
    (float Left, float Width, float UndoX) _laid;

    public NoticeLook(Compositor compositor, Motion.Keyframer keyframer)
    {
        _keyframer = keyframer;
        Visual = compositor.CreateContainerVisual();
        _shadow = new NineGridShadow(compositor);
        Visual.Children.InsertAtTop(_shadow.Visual);
        _paper = compositor.CreateSurfaceBrush();
        _paper.Stretch = CompositionStretch.Fill;
        var paper = compositor.CreateSpriteVisual();
        paper.Brush = _paper;
        paper.RelativeSizeAdjustment = Vector2.One;
        Visual.Children.InsertAtTop(paper);
        Undo = new UndoLook(compositor);
        Visual.Children.InsertAtTop(Undo.Visual);
        _lineBrush = compositor.CreateColorBrush();
        Countdown = compositor.CreateSpriteVisual();
        Countdown.Brush = _lineBrush;
        Visual.Children.InsertAtTop(Countdown);
        _pin = new PinVisual(compositor);
        Visual.Children.InsertAtTop(_pin.Visual);
        Visual.IsVisible = false;
    }

    /// <summary>The slip, for its motions: opacity, Y and a scale about its pin.</summary>
    public ContainerVisual Visual { get; }

    /// <summary>Undo, shown only while it is offered.</summary>
    public UndoLook Undo { get; }

    /// <summary>The countdown line along the slip's foot, for its shrinking (its X scale, about its left end).</summary>
    public SpriteVisual Countdown { get; }

    /// <summary>How far down the window the slip reaches with its shadow, logical px, while it shows.</summary>
    public double Foot { get; private set; }

    /// <summary>Undo on the window, logical px, while the slip offers it.</summary>
    public LogicalRect? UndoRect { get; private set; }

    /// <summary>
    /// Draws <paramref name="text"/> on the slip, with Undo beside it when
    /// <paramref name="undo"/>, centred in a window <paramref name="window"/>
    /// wide with its top <paramref name="top"/> down it, and shows it.
    /// </summary>
    public void Show(string text, double window, double top, Painting painting, bool undo = false)
    {
        var theme = painting.Theme;
        var contrast = theme.IsHighContrast;
        var hint = theme.Hint;
        var fill = contrast ? theme.Canvas : hint.Paper.At(1);
        var ink = contrast ? theme.CanvasText : hint.InkStrong;
        var write = painting.Pictures.Write;
        var undoWidth = undo ? UndoLook.Measure(painting) : 0;
        // Undo's words start its inset in: the gap is between the words.
        var after = undo ? Gap + undoWidth - UndoLook.Inset * 2 : 0;
        var most = Math.Max(2 * Padding + after + 1, Math.Min(MaxWidth, (float)window - 2 * Margin));
        var words = MathF.Ceiling(Math.Min(most - 2 * Padding - after, (float)Words.Measure(write, text, Type)));
        var width = MathF.Ceiling(Math.Max(MinWidth, words + after + 2 * Padding));
        var x = MathF.Round((width - words - after) / 2);
        using var laid = Words.Lay(write, text, Type, words + 1, 1, wrap: false, centred: false);
        var surface = painting.Pictures.Draw(width, Height, painting.Scale, painter =>
        {
            var slip = new RectF(0, 0, width, Height);
            painter.Fill(slip, 2, fill);
            if (contrast)
            {
                painter.Outline(slip, 2, 1, theme.CanvasText);
            }
            painter.Text(laid.Layout, x, Top, ink);
        });
        Release();
        (_surface, _paper.Surface) = (surface, surface);
        Visual.Size = new Vector2(width, Height);
        Visual.CenterPoint = new Vector3(width / 2, (float)PinY, 0);
        _shadow.Resize(width, Height);
        _shadow.Show(ShadowArt.Rest, contrast ? null : painting.Themed(ShadowArt.Rest.Name), painting.ArtScale);
        _pin.Show(PinColor.Sage, painting);
        var pin = (float)BoardMetrics.PinSize;
        _pin.Visual.Offset = new Vector3((width - pin) / 2, (float)PinY - pin / 2, 0);
        Undo.Visual.IsVisible = Countdown.IsVisible = undo;
        var undoX = x + words + Gap - UndoLook.Inset;
        if (undo)
        {
            Undo.Draw(painting);
            Undo.Visual.Offset = new Vector3(undoX, Top, 0);
            _lineBrush.Color = UndoLook.Ink(theme).ToColor();
            Countdown.Size = new Vector2(width - 2 * LineInset, LineHeight);
            Countdown.Offset = new Vector3(LineInset, Height - Below / 2 - LineHeight / 2, 0);
            Countdown.Scale = Vector3.One;
        }
        _laid = (MathF.Round(((float)window - width) / 2), width, undoX);
        Move(top);
        Visual.IsVisible = true;
    }

    /// <summary>Hangs the slip with its top <paramref name="top"/> down the window, at once.</summary>
    public void Move(double top)
    {
        var (left, _, undoX) = _laid;
        _keyframer.Place(Visual, left, top);
        Foot = top + Height + ShadowArt.Rest.Margin;
        UndoRect = Undo.Visual.IsVisible ? new LogicalRect(left + undoX, top + Top, Undo.Width, UndoLook.Height) : null;
    }

    /// <summary>Hidden, its picture let go of.</summary>
    public void Hide()
    {
        Visual.IsVisible = false;
        UndoRect = null;
        Release();
    }

    public void Dispose()
    {
        Release();
        Visual.Dispose();
    }

    void Release()
    {
        Undo.Dispose();
        _paper.Surface = null;
        _surface?.Dispose();
        _surface = null;
    }
}
