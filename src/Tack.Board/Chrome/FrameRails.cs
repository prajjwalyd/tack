using System.Numerics;
using Tack.Board.Theme;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Look;
using Windows.UI;
using Windows.UI.Composition;

namespace Tack.Board.Chrome;

/// <summary>
/// The metal frame: a rail down each side and one along the bottom, no top
/// rail (the board hangs from the screen edge). Bottom up: the bottom rail,
/// its brushed sheen, the side rails over its ends, then the brushed grain of
/// all three (streaks down the sides, across the bottom). Clipped to the
/// board's outline, its bottom corners rounded. The grain comes with the
/// devices; until then the rails are plain.
/// </summary>
sealed class FrameRails
{
    const float Rail = (float)BoardMetrics.FrameWidth;
    const float Height = (float)BoardMetrics.ElementHeight;

    /// <summary>A grain tile's length along its rail: the picture at half its pixels.</summary>
    const float GrainLength = 512;

    readonly Compositor _compositor;
    readonly CompositionLinearGradientBrush _bottomBrush;
    readonly CompositionLinearGradientBrush _sheenBrush;
    readonly CompositionLinearGradientBrush _leftBrush;
    readonly CompositionLinearGradientBrush _rightBrush;
    readonly ContainerVisual _bottomGrain;
    readonly CompositionSurfaceBrush _acrossGrain;
    readonly CompositionSurfaceBrush _downGrain;
    double _widest;

    public FrameRails(Compositor compositor, ChromeWidth width)
    {
        _compositor = compositor;
        Visual = compositor.CreateContainerVisual();
        var clip = new RoundedClip(compositor, BoardMetrics.BoardRadius);
        Visual.Clip = clip.Clip;
        _bottomBrush = Gradients.Down(compositor);
        _sheenBrush = Gradients.Across(compositor);
        _leftBrush = Gradients.Across(compositor);
        // The right rail is the left one turned round: its outer edge on the right.
        _rightBrush = Gradients.Linear(compositor, Vector2.UnitX, Vector2.Zero);
        var bottom = Sprite(_bottomBrush, new Vector2(0, Height - Rail));
        var sheen = Sprite(_sheenBrush, new Vector2(0, Height - Rail));
        var right = Sprite(_rightBrush, Vector2.Zero);
        var left = Sprite(_leftBrush, Vector2.Zero);
        left.Size = right.Size = new Vector2(Rail, Height);
        _bottomGrain = compositor.CreateContainerVisual();
        _bottomGrain.Offset = new Vector3(0, Height - Rail, 0);
        Visual.Children.InsertAtTop(_bottomGrain);
        _acrossGrain = compositor.CreateSurfaceBrush();
        _acrossGrain.Stretch = CompositionStretch.Fill;
        _downGrain = compositor.CreateSurfaceBrush();
        _downGrain.Stretch = CompositionStretch.Fill;
        var down = _downGrain;
        var rightGrain = Sprite(down, Vector2.Zero);
        var leftGrain = Sprite(down, Vector2.Zero);
        leftGrain.Size = rightGrain.Size = new Vector2(Rail, GrainLength);
        Grain = [_bottomGrain, rightGrain, leftGrain];
        clip.Follow(width, 0, Height);
        width.Size(bottom, 0, Rail);
        width.Size(sheen, 0, Rail);
        width.Right(right, -Rail, 0);
        width.Right(rightGrain, -Rail, 0);
    }

    public ContainerVisual Visual { get; }

    /// <summary>The layers that show the grain.</summary>
    public IReadOnlyList<Visual> Grain { get; }

    /// <summary>The grain's pictures, under Assets: across the bottom rail and down the sides.</summary>
    public static (string Across, string Down) GrainFiles { get; } = ("Board/chrome/grain-bottom.png", "Board/chrome/grain-side.png");

    /// <summary>The decoded grain, or none (the devices were let go): the rails are plain without it.</summary>
    public void SetGrain(ICompositionSurface? across, ICompositionSurface? down)
    {
        _acrossGrain.Surface = across;
        _downGrain.Surface = down;
        Tile(_widest);
    }

    public void Paint(FinishTones tones, RailSheen sheen)
    {
        Gradients.SetStops(_bottomBrush, FrameFinishes.BottomStops.Select(s => (s.At / Rail, tones.Bottom[s.Tone].ToColor())));
        var side = FrameFinishes.SideStops.Select(s => (s.At / Rail, tones.Side[s.Tone].ToColor())).ToArray();
        Gradients.SetStops(_leftBrush, side);
        Gradients.SetStops(_rightBrush, side);
        var ends = new Rgba(0, 0, 0, sheen.Ends).ToColor();
        Gradients.SetStops(_sheenBrush,
        [
            (0, ends),
            (RailSheen.BandsAt[0], White(sheen.Bands[0])),
            (RailSheen.GapsAt[0], White(0)),
            (RailSheen.BandsAt[1], White(sheen.Bands[1])),
            (RailSheen.GapsAt[1], White(0)),
            (RailSheen.BandsAt[2], White(sheen.Bands[2])),
            (1, ends),
        ]);
    }

    /// <summary>Enough grain along the bottom rail for the board drawn at most <paramref name="widest"/> wide.</summary>
    public void Tile(double widest)
    {
        _widest = widest;
        var count = _acrossGrain.Surface is null ? 0 : (int)Math.Ceiling(widest / GrainLength);
        var tiles = _bottomGrain.Children;
        while (tiles.Count > count)
        {
            tiles.Remove(tiles.Last());
        }
        while (tiles.Count < count)
        {
            var tile = _compositor.CreateSpriteVisual();
            tile.Brush = _acrossGrain;
            tile.Size = new Vector2(GrainLength, Rail);
            tile.Offset = new Vector3(tiles.Count * GrainLength, 0, 0);
            tiles.InsertAtTop(tile);
        }
    }

    static Color White(double alpha) => new Rgba(255, 255, 255, alpha).ToColor();

    SpriteVisual Sprite(CompositionBrush? brush, Vector2 at)
    {
        var sprite = _compositor.CreateSpriteVisual();
        sprite.Brush = brush;
        sprite.Offset = new Vector3(at, 0);
        Visual.Children.InsertAtTop(sprite);
        return sprite;
    }
}
