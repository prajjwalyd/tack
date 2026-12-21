using System.Numerics;
using Windows.UI.Composition;

namespace Tack.Board.Chrome;

/// <summary>
/// One of the felt's wool pictures, tiled across the felt from its top left:
/// a row of sprites sharing one brush over one decoded picture, as many as
/// the felt's width needs. Each tile is taller than the felt, so one row is
/// enough. The picture comes with the devices; until then the felt is plain.
/// </summary>
sealed class FeltTexture
{
    readonly Compositor _compositor;
    readonly CompositionSurfaceBrush _brush;
    readonly float _size;
    double _width;

    /// <param name="file">The picture, under Assets.</param>
    /// <param name="size">A tile's size, logical px (the picture is drawn at half its pixels, or fully for a soft one).</param>
    public FeltTexture(Compositor compositor, string file, double size)
    {
        (_compositor, File, _size) = (compositor, file, (float)size);
        Visual = compositor.CreateContainerVisual();
        _brush = compositor.CreateSurfaceBrush();
        _brush.Stretch = CompositionStretch.Fill;
    }

    public ContainerVisual Visual { get; }

    /// <summary>The picture's file, under Assets.</summary>
    public string File { get; }

    /// <summary>The decoded picture, or none (the devices were let go).</summary>
    public void SetPicture(ICompositionSurface? picture)
    {
        _brush.Surface = picture;
        Tile();
    }

    /// <summary>Enough tiles for a felt <paramref name="width"/> wide.</summary>
    public void Resize(double width)
    {
        _width = width;
        Tile();
    }

    void Tile()
    {
        var tiles = Visual.Children;
        var count = _brush.Surface is null ? 0 : Math.Max(1, (int)Math.Ceiling(_width / _size));
        while (tiles.Count > count)
        {
            tiles.Remove(tiles.Last());
        }
        while (tiles.Count < count)
        {
            var tile = _compositor.CreateSpriteVisual();
            tile.Brush = _brush;
            tile.Size = new Vector2(_size);
            tile.Offset = new Vector3(tiles.Count * _size, 0, 0);
            tiles.InsertAtTop(tile);
        }
    }
}
