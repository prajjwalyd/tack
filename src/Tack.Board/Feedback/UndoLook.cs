using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Prints;
using Tack.Core.Pinboard.Look;
using Tack.Core.Pinboard.Words;
using Windows.UI.Composition;

namespace Tack.Board.Feedback;

/// <summary>
/// The notice's Undo, as the XAML board's stock Button with a transparent
/// fill: "Undo" in a link blue (light on dark), 8 px in from its left and 14
/// from its right, 17 px tall. Under the pointer it takes the Button's
/// pointer-over look (a faint 4 px-round fill, the primary text colour), and
/// pressed its pressed look (fainter, the secondary text colour); high
/// contrast uses the system's highlight. The keyboard on it rings it. Its
/// three looks are drawn once per notice. UI thread only.
/// </summary>
sealed unsafe class UndoLook : IDisposable
{
    public const float Height = 17;
    const float Left = 8;
    const float Right = 14;
    const float Round = 4;

    /// <summary>A Button's words sit on a line of the font's own height, not on a fixed one.</summary>
    static readonly TextStyle Type = new("Segoe UI Variable Text", 12.5f, 400, Height, 0, TextStyle.FontBaseline);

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

    /// <summary>The words' ink at rest, which the countdown bar shares.</summary>
    public static Rgba Ink(Theme.BoardTheme theme) =>
        theme.IsHighContrast ? theme.CanvasText : theme.IsDark ? new Rgba(128, 190, 255, 1) : new Rgba(0, 102, 204, 1);

    /// <summary>How wide it is drawn with <paramref name="painting"/>, logical px.</summary>
    public static float Measure(Painting painting) =>
        MathF.Ceiling(Left + (float)Words.Measure(painting.Pictures.Write, ClearLabels.Undo, Type) + Right);

    /// <summary>Draws its three looks with <paramref name="painting"/>.</summary>
    public void Draw(Painting painting)
    {
        Release();
        _painting = painting;
        Width = Measure(painting);
        var theme = painting.Theme;
        var (dark, contrast) = (theme.IsDark, theme.IsHighContrast);
        using var words = Words.Lay(painting.Pictures.Write, ClearLabels.Undo, Type, Width - Left - Right + 1, 1, wrap: false, centred: false);
        var looks = new (Rgba? Fill, Rgba Ink)[]
        {
            (null, Ink(theme)),
            contrast ? (theme.Highlight, theme.HighlightText)
                : dark ? (new Rgba(255, 255, 255, 0.0837), new Rgba(255, 255, 255, 1)) : (new Rgba(249, 249, 249, 0.5), new Rgba(0, 0, 0, 0.894)),
            contrast ? (theme.Highlight, theme.HighlightText)
                : dark ? (new Rgba(255, 255, 255, 0.0326), new Rgba(255, 255, 255, 0.786)) : (new Rgba(249, 249, 249, 0.3), new Rgba(0, 0, 0, 0.62)),
        };
        for (var i = 0; i < looks.Length; i++)
        {
            var (fill, ink) = looks[i];
            _looks[i] = painting.Pictures.Draw(Width, Height, painting.Scale, painter =>
            {
                if (fill is { } f)
                {
                    painter.Fill(new RectF(0, 0, Width, Height), Round, f);
                }
                painter.Text(words.Layout, Left, 0, ink);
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
