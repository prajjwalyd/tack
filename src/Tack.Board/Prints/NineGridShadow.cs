using System.Numerics;
using Windows.UI.Composition;

namespace Tack.Board.Prints;

/// <summary>
/// A baked <see cref="ShadowArt"/> around a box, as the XAML board's: the
/// picture's corners drawn as they are and its edges stretched along the
/// box, from the copy baked for the screen's scale. A box smaller than the
/// corners squeezes them. Its sprite reaches past the box by the shadow's margin.
/// </summary>
sealed class NineGridShadow
{
    readonly CompositionSurfaceBrush _source;
    readonly CompositionNineGridBrush _grid;
    ShadowArt? _art;
    double _scale = 1;
    double _w;
    double _h;

    public NineGridShadow(Compositor compositor)
    {
        _source = compositor.CreateSurfaceBrush();
        _source.Stretch = CompositionStretch.Fill;
        _grid = compositor.CreateNineGridBrush();
        _grid.Source = _source;
        _grid.IsCenterHollow = true;
        Visual = compositor.CreateSpriteVisual();
        Visual.Brush = _grid;
    }

    public SpriteVisual Visual { get; }

    /// <summary>Shows <paramref name="art"/>'s <paramref name="picture"/> baked at <paramref name="scale"/>; none shows nothing (high contrast, or no devices).</summary>
    public void Show(ShadowArt? art, ICompositionSurface? picture, double scale)
    {
        (_art, _scale) = (picture is null ? null : art, scale);
        _source.Surface = picture;
        Visual.IsVisible = _art is not null;
        Fit();
    }

    /// <summary>The box the shadow falls from, logical px.</summary>
    public void Resize(double w, double h)
    {
        (_w, _h) = (w, h);
        Fit();
    }

    void Fit()
    {
        if (_art is not { } art)
        {
            return;
        }
        var margin = (float)art.Margin;
        var size = new Vector2((float)_w + 2 * margin, (float)_h + 2 * margin);
        Visual.Offset = new Vector3(-margin, -margin, 0);
        Visual.Size = size;
        // The grid's lines are in the picture's pixels; each is drawn its logical
        // width, or less when the box is too small for both corners.
        _grid.SetInsets((float)(art.Inset * _scale));
        var across = Squeeze(size.X, art.Inset) / (float)_scale;
        var down = Squeeze(size.Y, art.Inset) / (float)_scale;
        _grid.SetInsetScales(across, down, across, down);
    }

    static float Squeeze(float span, double inset) => (float)Math.Min(1, span / (2 * inset));
}
