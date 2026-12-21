using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Theme;
using Tack.Core.Pinboard.Look;
using Windows.UI.Composition;

namespace Tack.Board.Prints;

/// <summary>
/// A cover over a print's photo box (never the paper border), in the box's
/// empty colour and clear at rest: a refreshed picture flashes in under it,
/// the picture alone fading over that colour, never the paper. A note has none.
/// </summary>
sealed class PhotoCover
{
    readonly CompositionColorBrush _brush;

    public PhotoCover(Compositor compositor)
    {
        _brush = compositor.CreateColorBrush();
        Visual = compositor.CreateSpriteVisual();
        Visual.Brush = _brush;
        Visual.Opacity = 0;
    }

    /// <summary>The cover: its opacity.</summary>
    public SpriteVisual Visual { get; }

    /// <summary>The photo box's empty colour, which the cover is.</summary>
    public void Paint(Rgba empty) => _brush.Color = empty.ToColor();

    /// <summary>Over the photo at <paramref name="photo"/> (none for a note), in the card's px.</summary>
    public void Place(RectF? photo)
    {
        Visual.IsVisible = photo is not null;
        if (photo is { } box)
        {
            Visual.Offset = new Vector3(box.X, box.Y, 0);
            Visual.Size = new Vector2(box.W, box.H);
        }
    }
}
