using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Prints;
using Tack.Board.Theme;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Look;
using Windows.UI;
using Windows.UI.Composition;

namespace Tack.Board.Feedback;

/// <summary>
/// The notice's pill, as the XAML board's: one line of text, centred 14 px
/// under the board, at most 420 wide (and 16 short of each window edge),
/// fully rounded, a light or dark frosted fill with a hairline edge and two
/// soft shadows shaped by the pill (a close one 1 px down, a wide one 6 px
/// down drawn 4 px smaller all round); plain system colours with a border
/// and no shadow under high contrast. It hangs in the overlay, so it never
/// turns with the board. After a clear it carries Undo (<see cref="UndoLook"/>)
/// after the words, and a 2 px bar along its foot in Undo's colour that
/// shrinks to its left while Undo is offered. Drawn for each notice. UI thread only.
/// </summary>
sealed unsafe class NoticeLook : IDisposable
{
    /// <summary>How far under the board the pill and a little room past it reach, logical px: where the board takes the pointer while Undo is offered.</summary>
    public const double Reach = 14 + Height + 8;

    const float Top = (float)BoardMetrics.BoardHeight + 14;
    const float MaxWidth = 420;
    const float Margin = 16;
    const float Height = 6 + 16 + 7;
    const float Padding = 14;

    static readonly TextStyle Type = new("Segoe UI Variable Text", 12.5f, 500, 16, 0.1f);

    readonly CompositionSurfaceBrush _pill;
    readonly SpriteVisual _sprite;
    readonly (SpriteVisual Sprite, DropShadow Shadow, float Alpha, float Inset)[] _shadows;
    readonly CompositionColorBrush _barBrush;
    readonly CompositionRoundedRectangleGeometry _barShape;
    readonly Motion.Keyframer _keyframer;
    CompositionDrawingSurface? _surface;

    public NoticeLook(Compositor compositor, Motion.Keyframer keyframer)
    {
        Visual = compositor.CreateContainerVisual();
        _keyframer = keyframer;
        _pill = compositor.CreateSurfaceBrush();
        _pill.Stretch = CompositionStretch.Fill;
        _shadows = [Shadow(compositor, 6, 18, 0.26f, 4), Shadow(compositor, 1, 2, 0.12f, 0)];
        _sprite = compositor.CreateSpriteVisual();
        _sprite.Brush = _pill;
        Visual.Children.InsertAtTop(_sprite);
        Undo = new UndoLook(compositor);
        Visual.Children.InsertAtTop(Undo.Visual);
        _barBrush = compositor.CreateColorBrush();
        Bar = compositor.CreateSpriteVisual();
        Bar.Brush = _barBrush;
        // Round ends of 1 px, as XAML's Rectangle (RadiusX 1): they shrink with the bar, as XAML's did.
        _barShape = compositor.CreateRoundedRectangleGeometry();
        _barShape.CornerRadius = Vector2.One;
        Bar.Clip = compositor.CreateGeometricClip(_barShape);
        Visual.Children.InsertAtTop(Bar);
        Visual.IsVisible = false;
    }

    /// <summary>The pill and its shadows, for its motions: opacity, Y and a scale about its middle.</summary>
    public ContainerVisual Visual { get; }

    /// <summary>Undo, shown only while it is offered.</summary>
    public UndoLook Undo { get; }

    /// <summary>The countdown bar along the pill's foot, for its shrinking (its X scale, about its left end).</summary>
    public SpriteVisual Bar { get; }

    /// <summary>Undo on the window, logical px, while the pill offers it.</summary>
    public Core.Geometry.LogicalRect? UndoRect { get; private set; }

    /// <summary>
    /// Draws <paramref name="text"/> on the pill, with Undo after it when
    /// <paramref name="undo"/>, centred in a window <paramref name="window"/> wide, and shows it.
    /// </summary>
    public void Show(string text, double window, Painting painting, bool undo = false)
    {
        var theme = painting.Theme;
        var (dark, contrast) = (theme.IsDark, theme.IsHighContrast);
        var fillAlpha = dark ? 0.82 : 0.84;
        var fill = contrast ? theme.Canvas : dark ? new Rgba(30, 34, 32, fillAlpha) : new Rgba(253, 252, 250, fillAlpha);
        var edge = contrast ? theme.CanvasText : dark ? new Rgba(255, 255, 255, 0.10) : new Rgba(0, 0, 0, 0.08);
        var ink = contrast ? theme.CanvasText : dark ? new Rgba(242, 246, 243, 0.92) : new Rgba(28, 32, 30, 0.88);
        var write = painting.Pictures.Write;
        var undoWidth = undo ? UndoLook.Measure(painting) : 0;
        var most = Math.Max(2 * Padding + undoWidth + 1, Math.Min(MaxWidth, (float)window - 2 * Margin));
        var width = MathF.Ceiling(Math.Min(most, (float)Words.Measure(write, text, Type) + 2 * Padding + undoWidth));
        using var words = Words.Lay(write, text, Type, width - 2 * Padding - undoWidth, 1, wrap: false, centred: false);
        var surface = painting.Pictures.Draw(width, Height, painting.Scale, painter =>
        {
            var pill = new RectF(0, 0, width, Height);
            painter.Fill(pill, Height / 2, fill);
            painter.Outline(pill, Height / 2, contrast ? 1 : 0.5f, edge);
            painter.Text(words.Layout, Padding, 6, ink);
        });
        Release();
        _surface = surface;
        _pill.Surface = surface;
        var size = new Vector2(width, Height);
        Visual.Size = _sprite.Size = size;
        // It grows in about its centre.
        Visual.CenterPoint = new Vector3(size / 2, 0);
        var left = MathF.Round(((float)window - width) / 2);
        _keyframer.Place(Visual, left, Top);
        foreach (var (sprite, shadow, alpha, inset) in _shadows)
        {
            sprite.Offset = new Vector3(inset, inset, 0);
            sprite.Size = new Vector2(Math.Max(0, size.X - 2 * inset), Math.Max(0, size.Y - 2 * inset));
            sprite.IsVisible = !contrast;
            // The mask is the fill, which is partly see-through: each shadow is strengthened to keep its own alpha.
            shadow.Opacity = (float)Math.Min(1, alpha / fillAlpha);
        }
        Undo.Visual.IsVisible = Bar.IsVisible = undo;
        UndoRect = null;
        if (undo)
        {
            // Undo stands after the words, in the middle of the pill's height, as the Button's column did.
            Undo.Draw(painting);
            var at = new Vector2(width - undoWidth, MathF.Round((Height - UndoLook.Height) / 2));
            Undo.Visual.Offset = new Vector3(at, 0);
            UndoRect = new Core.Geometry.LogicalRect(left + at.X, Top + at.Y, undoWidth, UndoLook.Height);
            _barBrush.Color = UndoLook.Ink(theme).ToColor();
            Bar.Size = _barShape.Size = new Vector2(Math.Max(0, width - 24), 2);
            Bar.Offset = new Vector3(12, Height - 1 - 2, 0);
            Bar.Scale = Vector3.One;
        }
        Visual.IsVisible = true;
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
        Undo.Dispose();
        Visual.Dispose();
    }

    void Release()
    {
        Undo.Dispose();
        _pill.Surface = null;
        _surface?.Dispose();
        _surface = null;
    }

    (SpriteVisual, DropShadow, float, float) Shadow(Compositor compositor, float y, float blur, float alpha, float inset)
    {
        var shadow = compositor.CreateDropShadow();
        shadow.Color = Color.FromArgb(255, 0, 0, 0);
        shadow.Offset = new Vector3(0, y, 0);
        shadow.BlurRadius = blur;
        shadow.Mask = _pill;
        var sprite = compositor.CreateSpriteVisual();
        sprite.Shadow = shadow;
        Visual.Children.InsertAtTop(sprite);
        return (sprite, shadow, alpha, inset);
    }
}
