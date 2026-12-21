using System.Numerics;
using Tack.Board.Drawing;
using Tack.Board.Theme;
using Tack.Core.Appearance;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Look;
using Windows.UI.Composition;

namespace Tack.Board.Chrome;

/// <summary>
/// The board's material: the felt (the user's colour, its wash, vignette and
/// wool), the metal frame in the chosen finish with its corner caps, the shade
/// where it tucks under the screen edge and its drop shadow; a plain board in
/// high contrast. All compositor visuals, bottom up: the shadow and ring, the
/// rails, the felt, the caps, the inner shade, the tuck shade. Everything but
/// the wool and the grain is colours and gradients, so it shows at once, before
/// the devices are made. Every part follows how wide it is drawn
/// (<see cref="ChromeWidth"/>), so a new width glides in the compositor.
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
        Width = new ChromeWidth(compositor, Visual);
        _material = compositor.CreateContainerVisual();
        _shadow = new BoardShadow(compositor, Width);
        _rails = new FrameRails(compositor, Width);
        _felt = new FeltLayer(compositor, Width);
        _leftCap = new CornerCap(compositor, mirrored: false);
        _rightCap = new CornerCap(compositor, mirrored: true);
        _innerShade = new InnerShade(compositor, Width);
        _tuckShade = new TuckShade(compositor, Width);
        _plain = new PlainBoard(compositor, Width);
        Width.Size(Visual, 0, BoardMetrics.ElementHeight);
        var capTop = BoardMetrics.ElementHeight - BoardMetrics.CapSize;
        _leftCap.Visual.Offset = new Vector3(0, (float)capTop, 0);
        Width.Right(_rightCap.Visual, -BoardMetrics.CapSize, capTop);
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

    /// <summary>The layers that show them.</summary>
    public IEnumerable<Visual> ArtLayers => [.. _felt.Wool.Select(w => w.Visual), .. _rails.Grain];

    /// <summary>Shows the wool and the grain from <paramref name="art"/>, or none (the devices were let go).</summary>
    public void SetArt(ArtLibrary? art)
    {
        foreach (var wool in _felt.Wool)
        {
            wool.SetPicture(art?.Surface(wool.File));
        }
        _rails.SetGrain(art?.Surface(FrameRails.GrainFiles.Across), art?.Surface(FrameRails.GrainFiles.Down));
    }

    /// <summary>How wide it is drawn: every part follows it, in the compositor.</summary>
    public ChromeWidth Width { get; }

    /// <summary>Enough wool and grain for it drawn at most <paramref name="widest"/> wide.</summary>
    public void Tile(double widest)
    {
        _rails.Tile(widest);
        _felt.Tile(widest);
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
