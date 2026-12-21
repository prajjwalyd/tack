using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Theme;
using Tack.Core.Appearance;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Look;
using Windows.UI.Composition;

namespace Tack.Board.Chrome;

/// <summary>
/// The board's material, as the XAML board's chrome: the felt (the user's
/// colour, its wash, vignette and wool), the metal frame in the chosen finish
/// with its corner caps, the shade where it tucks under the screen edge and
/// its drop shadow; a plain board in high contrast. All compositor visuals,
/// bottom up: the shadow and ring, the rails, the felt, the caps, the inner
/// shade, the tuck shade. Everything but the wool and the grain is colours
/// and gradients, so it shows at once, before the devices are made.
/// </summary>
sealed class BoardChrome
{
    readonly ContainerVisual _material;
    readonly BoardShadow _shadow;
    readonly FrameRails _rails;
    readonly FeltLayer _felt;
    readonly CornerCap _leftCap;
    readonly CornerCap _rightCap;
    readonly InnerShade _innerShade;
    readonly TuckShade _tuckShade;
    readonly PlainBoard _plain;

    public BoardChrome(Compositor compositor)
    {
        Visual = compositor.CreateContainerVisual();
        _material = compositor.CreateContainerVisual();
        _shadow = new BoardShadow(compositor);
        _rails = new FrameRails(compositor);
        _felt = new FeltLayer(compositor);
        _leftCap = new CornerCap(compositor, mirrored: false);
        _rightCap = new CornerCap(compositor, mirrored: true);
        _innerShade = new InnerShade(compositor);
        _tuckShade = new TuckShade(compositor);
        _plain = new PlainBoard(compositor);
        Visual[] layers = [_shadow.Visual, _rails.Visual, _felt.Visual, _leftCap.Visual, _rightCap.Visual, _innerShade.Visual, _tuckShade.Visual];
        foreach (var layer in layers)
        {
            _material.Children.InsertAtTop(layer);
        }
        Visual.Children.InsertAtTop(_material);
        Visual.Children.InsertAtTop(_plain.Visual);
    }

    /// <summary>The cork: everything under the prints, the board's whole size.</summary>
    public ContainerVisual Visual { get; }

    /// <summary>The pictures it shows, once the devices are ready: the wool and the grain.</summary>
    public IEnumerable<string> ArtFiles => [.. _felt.Wool.Select(w => w.File), FrameRails.GrainFiles.Across, FrameRails.GrainFiles.Down];

    /// <summary>Shows the wool and the grain from <paramref name="art"/>, or none (the devices were let go).</summary>
    public void SetArt(ArtLibrary? art)
    {
        foreach (var wool in _felt.Wool)
        {
            wool.SetPicture(art?.Surface(wool.File));
        }
        _rails.SetGrain(art?.Surface(FrameRails.GrainFiles.Across), art?.Surface(FrameRails.GrainFiles.Down));
    }

    public void Resize(double width)
    {
        if (width <= 0)
        {
            return;
        }
        Visual.Size = new Vector2((float)width, (float)BoardMetrics.ElementHeight);
        _shadow.Resize(width);
        _rails.Resize(width);
        _felt.Resize(width);
        var capTop = (float)(BoardMetrics.ElementHeight - BoardMetrics.CapSize);
        _leftCap.Visual.Offset = new Vector3(0, capTop, 0);
        _rightCap.Visual.Offset = new Vector3((float)(width - BoardMetrics.CapSize), capTop, 0);
        _innerShade.Resize(width);
        _tuckShade.Resize(width);
        _plain.Resize(width);
    }

    public void Paint(BoardTheme theme, Frame frame)
    {
        var plain = theme.IsHighContrast;
        // High contrast: a plain board outlined in the system's colours, no shades.
        _material.IsVisible = !plain;
        _plain.Paint(theme, plain);
        if (plain)
        {
            return;
        }
        var dark = theme.IsDark;
        var felt = theme.FeltTones;
        var finish = FrameFinishes.For(frame).In(dark);
        _shadow.Paint(dark);
        _rails.Paint(finish, RailSheen.In(dark));
        _felt.Paint(felt);
        _leftCap.Paint(finish.Cap, CapShade.In(dark));
        _rightCap.Paint(finish.Cap, CapShade.In(dark));
        _innerShade.Paint(felt.InnerShade);
        _tuckShade.Paint(felt.TuckShade);
    }
}
