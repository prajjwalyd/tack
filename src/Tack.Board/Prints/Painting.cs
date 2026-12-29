using Tack.Board.Devices;
using Tack.Board.Drawing;
using Tack.Board.Theme;
using Tack.Core.Pinboard.Look;
using Windows.UI.Composition;

namespace Tack.Board.Prints;

/// <summary>
/// What drawing a print's face and art takes, once the devices are ready:
/// the compositor's graphics device, the art, the devices, the thumbnails the
/// worker decoded (taken as they are drawn), the colours, and the screen's
/// scale with the detail to paint in and the art's baked scale for it.
/// </summary>
sealed class Painting(
    CompositionGraphicsDevice graphics, ArtLibrary art, SmallPictures pictures, GraphicsDevices devices, Dictionary<string, Decoded> photos, BoardTheme theme, double scale)
{
    public CompositionGraphicsDevice Graphics { get; } = graphics;

    public ArtLibrary Art { get; } = art;

    public SmallPictures Pictures { get; } = pictures;

    public GraphicsDevices Devices { get; } = devices;

    /// <summary>Decoded thumbnails by <see cref="PhotoFit.Key"/>; one drawn is taken out and released.</summary>
    public Dictionary<string, Decoded> Photos { get; } = photos;

    public BoardTheme Theme { get; } = theme;

    /// <summary>The screen's physical px per logical px.</summary>
    public double Scale { get; } = scale;

    /// <summary>The pixels per logical px to paint with, finer than the screen's: <see cref="PaintDetail"/>.</summary>
    public double Detail { get; } = PaintDetail.Of(scale);

    /// <summary>The baked art's scale for <see cref="Scale"/>.</summary>
    public double ArtScale { get; } = ArtLibrary.ScaleFor(scale);

    /// <summary>A baked picture in this theme at this scale, e.g. "rest" is Board/rest-dark-200.png.</summary>
    public CompositionDrawingSurface? Themed(string name) => Art.Surface(ArtLibrary.Baked(Theme.Themed(name), ArtScale));

    /// <summary>A baked picture the same in every theme at this scale, e.g. "button" is Board/button-200.png.</summary>
    public CompositionDrawingSurface? Plain(string name) => Art.Surface(ArtLibrary.Baked(name, ArtScale));
}
