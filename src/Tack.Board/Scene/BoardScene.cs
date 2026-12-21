using System.Numerics;
using Tack.Board.Chrome;
using Tack.Board.Theme;
using Tack.Core.Pinboard;
using Windows.UI.Composition;

namespace Tack.Board.Scene;

/// <summary>
/// The board's visual tree, the XAML board's layers without XAML, in
/// logical px under a root scaled to the monitor's DPI; y 0 is the screen edge.
/// <list type="bullet">
/// <item>Stage: centred at the top, as wide as the board; carries the hinge's perspective.</item>
/// <item>Board: the hinged board, 174 tall at y -24, turning about (50%, 24) to fold up under the edge.</item>
/// <item>Cork: the chrome, the board's whole size, gliding to a new one (<see cref="Row.CorkSlide"/>).</item>
/// <item>Rail: the row's viewport, from the screen edge 360 down into the overhang; clipped at the board's sides when the row overflows.</item>
/// <item>Track: the row itself, in a layer at the board's centre, moved left by the scroll (its X, apart from the centring, which changes with the width as the scroll glides): prints sit at x relative to it.</item>
/// <item>Strips: the edge fades, just above the rail.</item>
/// <item>Veil: the unlit veil over everything on the board, shown while folded.</item>
/// <item>Overlay: over the whole window, in its logical px, never turning with the board: flights, the notice and the tip.</item>
/// </list>
/// </summary>
sealed class BoardScene
{
    readonly RoundedClip _veilClip;
    readonly CompositionColorBrush _veilBrush;
    readonly ContainerVisual _middle;

    public BoardScene(Compositor compositor)
    {
        Root = compositor.CreateContainerVisual();
        Stage = compositor.CreateContainerVisual();
        Board = compositor.CreateContainerVisual();
        Board.Offset = new Vector3(0, (float)-BoardMetrics.TopHidden, 0);
        Chrome = new BoardChrome(compositor);
        Rail = compositor.CreateContainerVisual();
        Rail.Offset = new Vector3(0, (float)BoardMetrics.TopHidden, 0);
        Track = compositor.CreateContainerVisual();
        _middle = compositor.CreateContainerVisual();
        Strips = compositor.CreateContainerVisual();
        Strips.Offset = Rail.Offset;
        _veilBrush = compositor.CreateColorBrush();
        Veil = compositor.CreateSpriteVisual();
        Veil.Brush = _veilBrush;
        _veilClip = new RoundedClip(compositor, BoardMetrics.BoardRadius);
        Veil.Clip = _veilClip.Clip;
        Root.Children.InsertAtTop(Stage);
        Stage.Children.InsertAtTop(Board);
        Board.Children.InsertAtTop(Chrome.Visual);
        Board.Children.InsertAtTop(Rail);
        Rail.Children.InsertAtTop(_middle);
        _middle.Children.InsertAtTop(Track);
        Board.Children.InsertAtTop(Strips);
        Board.Children.InsertAtTop(Veil);
        Overlay = compositor.CreateContainerVisual();
        Root.Children.InsertAtTop(Overlay);
    }

    public ContainerVisual Root { get; }

    public ContainerVisual Stage { get; }

    public ContainerVisual Board { get; }

    public BoardChrome Chrome { get; }

    public ContainerVisual Rail { get; }

    public ContainerVisual Track { get; }

    public ContainerVisual Strips { get; }

    public SpriteVisual Veil { get; }

    public ContainerVisual Overlay { get; }

    /// <summary>
    /// Where a print's <paramref name="slot"/> on the track shows on the
    /// window, the board flat, as a term of <paramref name="expression"/>
    /// (whose references it sets): it follows the row's glides and scroll and
    /// the board's width as the compositor plays them.
    /// </summary>
    public string SlotOnWindow(ExpressionAnimation expression, Visual slot)
    {
        expression.SetReferenceParameter("stage", Stage);
        expression.SetReferenceParameter("board", Board);
        expression.SetReferenceParameter("rail", Rail);
        expression.SetReferenceParameter("middle", _middle);
        expression.SetReferenceParameter("track", Track);
        expression.SetReferenceParameter("slot", slot);
        return "Vector3(stage.Offset.X + middle.Offset.X + track.Offset.X + slot.Offset.X, "
            + "board.Offset.Y + rail.Offset.Y + track.Offset.Y + slot.Offset.Y, 0)";
    }

    /// <summary>The cork's visual, which the edge fades show a picture of.</summary>
    public Visual Cork => Chrome.Visual;

    /// <summary>
    /// Lays the tree out for a board <paramref name="width"/> wide in a window
    /// <paramref name="window"/> wide (logical px) on a monitor at <paramref name="scale"/>,
    /// The scroll is the track's X, the scroller's to move.
    /// </summary>
    public void Layout(double window, double width, double scale)
    {
        var w = (float)width;
        Root.Scale = new Vector3((float)scale, (float)scale, 1);
        // Centred on whole pixels, as XAML's layout rounding places it.
        Stage.Offset = new Vector3((float)(Math.Round((window - width) / 2 * scale) / scale), 0, 0);
        Stage.Size = new Vector2(w, (float)(BoardMetrics.TopHidden + BoardMetrics.RailHeight));
        Board.Size = new Vector2(w, (float)BoardMetrics.ElementHeight);
        Rail.Size = new Vector2(w, (float)BoardMetrics.RailHeight);
        _middle.Offset = new Vector3((float)(width / 2), 0, 0);
        Veil.Size = Board.Size;
        _veilClip.Resize(width, BoardMetrics.ElementHeight);
    }

    /// <summary>The veil's colour, and whether it shows at all (never in high contrast).</summary>
    public void PaintVeil(BoardTheme theme)
    {
        _veilBrush.Color = theme.Unlit.ToColor();
        Veil.IsVisible = !theme.IsHighContrast;
    }
}
