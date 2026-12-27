using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Prints;
using Tack.Board.Theme;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Look;
using Windows.UI.Composition;

namespace Tack.Board.Feedback;

/// <summary>
/// A small paper slip, what the empty board's card, the notices and the tip
/// are all made of: the note paper a shade off, flat, its shadow at rest, a
/// sage pin at its top, and its words in one dark ink under the pin's head.
/// Under high contrast, plain system colours with an outline and no shadow.
/// It turns and scales about its pin. What a slip has besides goes on
/// <see cref="Visual"/>. UI thread only.
/// </summary>
sealed class PaperSlip : IDisposable
{
    /// <summary>The pin's centre, down from the slip's top.</summary>
    public const double PinY = 9;

    /// <summary>The words' first line, down from the slip's top: under the pin's head.</summary>
    public const float Top = 16;

    /// <summary>Room left and right of the words.</summary>
    public const float Side = 16;

    /// <summary>Room under the words.</summary>
    public const float Below = 10;

    /// <summary>A slip of one line.</summary>
    public const float OneLine = Top + TextStyle.SlipLine + Below;

    const float Radius = 2;

    readonly NineGridShadow _shadow;
    readonly CompositionSurfaceBrush _paper;
    readonly PinVisual _pin;
    CompositionDrawingSurface? _surface;

    public PaperSlip(Compositor compositor)
    {
        Visual = compositor.CreateContainerVisual();
        _shadow = new NineGridShadow(compositor);
        _paper = compositor.CreateSurfaceBrush();
        _paper.Stretch = CompositionStretch.Fill;
        var paper = compositor.CreateSpriteVisual();
        paper.Brush = _paper;
        paper.RelativeSizeAdjustment = Vector2.One;
        _pin = new PinVisual(compositor);
        Visual.Children.InsertAtTop(_shadow.Visual);
        Visual.Children.InsertAtTop(paper);
        Visual.Children.InsertAtTop(_pin.Visual);
    }

    public ContainerVisual Visual { get; }

    /// <summary>Draws the slip <paramref name="width"/> by <paramref name="height"/>, and on it what <paramref name="words"/> draws in the ink it is given.</summary>
    public void Draw(double width, double height, Painting painting, Action<Painter, Rgba> words)
    {
        var theme = painting.Theme;
        var contrast = theme.IsHighContrast;
        var surface = painting.Pictures.Draw(width, height, painting.Scale, painter => words(painter, Sheet(painter, width, height, theme)));
        Release();
        (_surface, _paper.Surface) = (surface, surface);
        Visual.Size = new Vector2((float)width, (float)height);
        Visual.CenterPoint = new Vector3((float)width / 2, (float)PinY, 0);
        _shadow.Resize(width, height);
        _shadow.Show(ShadowArt.Rest, contrast ? null : painting.Themed(ShadowArt.Rest.Name), painting.ArtScale);
        _pin.Show(PinColor.Sage, painting);
        _pin.Visual.Offset = PinVisual.At(width, PinY);
    }

    /// <summary>Draws the paper itself, and gives the ink to write on it with: a corner button's label is a piece of the same.</summary>
    public static Rgba Sheet(Painter painter, double width, double height, BoardTheme theme)
    {
        var sheet = new RectF(0, 0, width, height);
        if (!theme.IsHighContrast)
        {
            painter.Fill(sheet, Radius, theme.Slip.Paper.At(1));
            return theme.Slip.Ink;
        }
        painter.Fill(sheet, Radius, theme.Canvas);
        painter.Outline(sheet, Radius, 1, theme.CanvasText);
        return theme.CanvasText;
    }

    /// <summary>Its picture is let go of, until it is drawn again.</summary>
    public void Release()
    {
        _paper.Surface = null;
        _surface?.Dispose();
        _surface = null;
    }

    public void Dispose()
    {
        Release();
        Visual.Dispose();
    }
}
