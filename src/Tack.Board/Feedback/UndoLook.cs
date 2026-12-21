using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Prints;
using Tack.Core.Pinboard.Look;
using Tack.Core.Pinboard.Words;
using Windows.UI.Composition;
using Windows.Win32.Graphics.DirectWrite;

namespace Tack.Board.Feedback;

/// <summary>
/// The notice slip's Undo: a quiet text button, "Undo" semibold and
/// underlined in the felt's own colour, darkened to read on the paper
/// (<see cref="SlipInk"/>), on a line 24 px tall so it is easy to hit. Under
/// the pointer a faint wash of that ink rounds behind it, and held down a
/// stronger one; high contrast uses the system's text and highlight colours.
/// The keyboard on it rings it. Its three looks are drawn once per notice.
/// UI thread only.
/// </summary>
sealed unsafe class UndoLook : IDisposable
{
    /// <summary>Its line: tall enough to hit easily.</summary>
    public const float Height = 24;

    /// <summary>How far in from its sides the word sits.</summary>
    public const float Inset = 6;

    const float Round = 4;
    const double OverWash = 0.08;
    const double PressedWash = 0.15;

    readonly CompositionSurfaceBrush _brush;
    readonly KeyboardRing _ring;
    readonly CompositionDrawingSurface?[] _looks = new CompositionDrawingSurface?[3];
    Painting? _painting;
    bool _over;
    bool _pressed;
    bool _focused;

    public UndoLook(Compositor compositor)
    {
        Visual = compositor.CreateContainerVisual();
        _brush = compositor.CreateSurfaceBrush();
        _brush.Stretch = CompositionStretch.Fill;
        var face = compositor.CreateSpriteVisual();
        face.Brush = _brush;
        face.RelativeSizeAdjustment = Vector2.One;
        Visual.Children.InsertAtTop(face);
        // As the system's focus visual sits around a Button: 3 px out, round to its corners.
        _ring = new KeyboardRing(Visual, 3, Round + 3);
    }

    public ContainerVisual Visual { get; }

    /// <summary>Its width, logical px.</summary>
    public float Width { get; private set; }

    /// <summary>Undo's type: the slip's words, semibold.</summary>
    public static TextStyle Type { get; } = NoticeLook.Type with { Weight = 600 };

    /// <summary>The ink of the words at rest, which the countdown line shares: the felt, readable on the slip.</summary>
    public static Rgba Ink(Theme.BoardTheme theme) =>
        theme.IsHighContrast ? theme.CanvasText : SlipInk.On(theme.FeltTones.Felt, theme.Hint.Paper).At(1);

    /// <summary>How wide it is drawn with <paramref name="painting"/>, logical px.</summary>
    public static float Measure(Painting painting) =>
        MathF.Ceiling(2 * Inset + (float)Words.Measure(painting.Pictures.Write, ClearLabels.Undo, Type));

    /// <summary>Draws its three looks with <paramref name="painting"/>.</summary>
    public void Draw(Painting painting)
    {
        Release();
        _painting = painting;
        Width = Measure(painting);
        var theme = painting.Theme;
        var ink = Ink(theme);
        using var words = Words.Lay(painting.Pictures.Write, ClearLabels.Undo, Type, Width - 2 * Inset + 1, 1, wrap: false, centred: false);
        words.Layout->SetUnderline(true, new DWRITE_TEXT_RANGE { startPosition = 0, length = (uint)ClearLabels.Undo.Length });
        var looks = theme.IsHighContrast
            ? new (Rgba? Fill, Rgba Ink)[] { (null, ink), (theme.Highlight, theme.HighlightText), (theme.Highlight, theme.HighlightText) }
            : [(null, ink), (ink.Rgb.At(OverWash), ink), (ink.Rgb.At(PressedWash), ink)];
        for (var i = 0; i < looks.Length; i++)
        {
            var (fill, colour) = looks[i];
            _looks[i] = painting.Pictures.Draw(Width, Height, painting.Scale, painter =>
            {
                if (fill is { } f)
                {
                    painter.Fill(new RectF(0, 0, Width, Height), Round, f);
                }
                painter.Text(words.Layout, Inset, 0, colour);
            });
        }
        Visual.Size = new Vector2(Width, Height);
        _ring.Fit(Width, Height);
        _ring.Repaint(theme);
        Paint();
    }

    /// <summary>Under the pointer (<paramref name="over"/>), held down (<paramref name="pressed"/>), and with the keyboard (<paramref name="focused"/>).</summary>
    public void Set(bool over, bool pressed, bool focused)
    {
        (_over, _pressed, _focused) = (over, pressed, focused);
        Paint();
    }

    public void Dispose() => Release();

    void Paint()
    {
        _brush.Surface = _looks[_pressed && _over ? 2 : _over ? 1 : 0];
        if (_painting is { } painting)
        {
            _ring.Show(_focused, painting.Theme);
        }
    }

    void Release()
    {
        _brush.Surface = null;
        for (var i = 0; i < _looks.Length; i++)
        {
            _looks[i]?.Dispose();
            _looks[i] = null;
        }
    }
}
