using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Prints;
using Tack.Board.Theme;
using Tack.Core.Pinboard.Look;
using Windows.UI;
using Windows.UI.Composition;

namespace Tack.Board.Scene;

/// <summary>
/// The drop cue's "Drop to pin" pill, as the XAML board's: a small down
/// arrow onto a line, then the words, on the notice's frosted fill with its
/// hairline edge, and two soft shadows shaped by the pill (a close one 1 px
/// down and a wide one 6 px down, 4 px smaller all round); plain system
/// colours with a border and no shadow under high contrast. Drawn once per
/// theme; nothing until the devices are ready.
/// </summary>
sealed unsafe class DropLabel
{
    const float PillHeight = 6 + 16 + 7;
    const float Left = 11;
    const float Right = 13;
    const float Spacing = 6;
    const string Words = "Drop to pin";

    static readonly TextStyle Type = new("Segoe UI Variable Text", 12.5f, 600, 16, 0.1f);

    readonly CompositionSurfaceBrush _pill;
    readonly SpriteVisual _sprite;
    readonly (SpriteVisual Sprite, DropShadow Shadow, float Alpha, float Inset)[] _shadows;
    CompositionDrawingSurface? _surface;
    string? _drawn;
    readonly Motion.Keyframer _keyframer;

    public DropLabel(Compositor compositor, Motion.Keyframer keyframer)
    {
        Visual = compositor.CreateContainerVisual();
        _keyframer = keyframer;
        _pill = compositor.CreateSurfaceBrush();
        _pill.Stretch = CompositionStretch.Fill;
        _shadows = [Shadow(compositor, 6, 18, 0.26f, 4), Shadow(compositor, 1, 2, 0.12f, 0)];
        _sprite = compositor.CreateSpriteVisual();
        _sprite.Brush = _pill;
        Visual.Children.InsertAtTop(_sprite);
    }

    /// <summary>The pill and its shadows, scaling about its middle.</summary>
    public ContainerVisual Visual { get; }

    /// <summary>Centres it in an area <paramref name="size"/> big.</summary>
    public void Centre(Vector2 size) =>
        _keyframer.Place(Visual, MathF.Round((size.X - Visual.Size.X) / 2), MathF.Round((size.Y - PillHeight) / 2));

    /// <summary>Draws it for <paramref name="theme"/>, unless it already is; nothing without <paramref name="painting"/>.</summary>
    public void Paint(BoardTheme theme, Painting? painting)
    {
        if (painting is null)
        {
            Visual.IsVisible = false;
            return;
        }
        Visual.IsVisible = true;
        var key = $"{theme.IsDark} {theme.IsHighContrast} {theme.Canvas} {theme.CanvasText} {painting.Scale}";
        if (key == _drawn)
        {
            return;
        }
        _drawn = key;
        var dark = theme.IsDark;
        var contrast = theme.IsHighContrast;
        var fillAlpha = dark ? 0.82 : 0.84;
        var fill = contrast ? theme.Canvas : dark ? new Rgba(30, 34, 32, fillAlpha) : new Rgba(253, 252, 250, fillAlpha);
        var edge = contrast ? theme.CanvasText : dark ? new Rgba(255, 255, 255, 0.10) : new Rgba(0, 0, 0, 0.08);
        var ink = contrast ? theme.CanvasText : dark ? new Rgba(242, 246, 243, 0.92) : new Rgba(28, 32, 30, 0.88);
        var pictures = painting.Pictures;
        var textWidth = (float)Drawing.Words.Measure(pictures.Write, Words, Type);
        var width = MathF.Ceiling(Left + Icon.Arrow.Grid + Spacing + textWidth + Right);
        using var words = Drawing.Words.Lay(pictures.Write, Words, Type, textWidth + 1, 1, wrap: false, centred: false);
        var surface = pictures.Draw(width, PillHeight, painting.Scale, painter =>
        {
            var pill = new RectF(0, 0, width, PillHeight);
            painter.Fill(pill, PillHeight / 2, fill);
            painter.Outline(pill, PillHeight / 2, contrast ? 1 : 0.5f, edge);
            IconDrawer.Draw(painter, Icon.Arrow, Left, (PillHeight - Icon.Arrow.Grid) / 2, ink);
            painter.Text(words.Layout, Left + Icon.Arrow.Grid + Spacing, 6, ink);
        });
        _surface?.Dispose();
        _surface = surface;
        _pill.Surface = surface;
        var size = new Vector2(width, PillHeight);
        Visual.Size = _sprite.Size = size;
        Visual.CenterPoint = new Vector3(size / 2, 0);
        foreach (var (sprite, shadow, alpha, inset) in _shadows)
        {
            sprite.Offset = new Vector3(inset, inset, 0);
            sprite.Size = new Vector2(Math.Max(0, size.X - 2 * inset), Math.Max(0, size.Y - 2 * inset));
            sprite.IsVisible = !contrast;
            // The mask is the fill, which is partly see-through: each shadow is strengthened to keep its own alpha.
            shadow.Opacity = (float)Math.Min(1, alpha / fillAlpha);
        }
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
