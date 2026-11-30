using Tack.Board.Hosting;
using Tack.Board.Interop;
using Tack.Board.Motion;
using Tack.Board.Row;
using Tack.Board.Scene;
using Tack.Board.Theme;
using Tack.Core.Appearance;
using Tack.Core.Geometry;
using Tack.Core.Pinboard;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Layout;
using Tack.Core.Pinboard.Motion;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;

namespace Tack.Board;

/// <summary>
/// The board's frame, everything made at once on a reveal without a GPU
/// device: the compositor, the window and its composition target, and the
/// visual tree with its colours and gradients (the felt, the frame, the
/// shades, the veil, blank cards), with the hinge to swing it. About a dozen
/// ms, so the board starts to come down before its devices exist. Released
/// whole. UI thread only.
/// </summary>
sealed class BoardFrame : IDisposable
{
    /// <summary>
    /// How far past the board its drawing reaches, logical px: the wide drop
    /// shadow (45 px past the sides, down to 209 px below the edge) and the
    /// swing's overshoot. The window's region is the board and this, so the
    /// shadow is drawn; the pointer is the board's only within it.
    /// </summary>
    const double ReachSides = 56;
    const double ReachDown = 216;

    readonly DesktopWindowTarget _target;
    readonly RailFades _fades;

    BoardFrame(BoardPlace place, MotionClock clock)
    {
        Compositor = new Compositor();
        Window = new BoardWindow(place);
        _target = CompositionInterop.CreateTarget(Compositor, Window.Handle);
        Scene = new BoardScene(Compositor);
        _target.Root = Scene.Root;
        Keyframer = new Keyframer(Compositor);
        Hinge = new Hinge(Keyframer, Scene.Stage, Scene.Board, Scene.Veil);
        Views = new PrintViews(Scene, Compositor);
        _fades = new RailFades(Scene, clock);
        Place = place;
    }

    public Compositor Compositor { get; }

    public BoardWindow Window { get; }

    public BoardScene Scene { get; }

    public Keyframer Keyframer { get; }

    public Hinge Hinge { get; }

    public PrintViews Views { get; }

    /// <summary>Where the window is, or last was.</summary>
    public BoardPlace Place { get; private set; }

    /// <summary>The board's width, logical px.</summary>
    public double Width { get; private set; }

    /// <summary>
    /// The board on screen with its lift margin, physical px, as the XAML board
    /// reports it (Core's <see cref="RowLayout.BoardRect"/>): where it takes the
    /// pointer, and what a picture of it takes.
    /// </summary>
    public Rect BoardOnScreen => RowLayout.BoardRect(Place.LogicalWidth, Width, Place.Scale) is var r
        ? r with { X = Place.Position.X + r.X, Y = Place.Position.Y + r.Y }
        : default;

    double StageX => Math.Round((Place.LogicalWidth - Width) / 2 * Place.Scale) / Place.Scale;

    /// <summary>Makes the frame for a board at <paramref name="place"/>, its window hidden.</summary>
    public static BoardFrame Make(BoardPlace place, MotionClock clock)
    {
        DispatcherThread.Ensure();
        return new BoardFrame(place, clock);
    }

    /// <summary>Lays the frame out for <paramref name="row"/> at <paramref name="place"/>: sizes, the region, the clip and the fades.</summary>
    public void Layout(PrintRow row, BoardPlace place)
    {
        Place = place;
        var layout = row.Current;
        Width = layout.BoardWidth;
        Scene.Layout(place.LogicalWidth, Width, place.Scale, row.Scroll);
        Hinge.Aim(Width);
        Views.Place(row);
        var edges = layout.Fits ? default : new ScrollEdges(row.Scroll > 0.5, row.Scroll < layout.ScrollExtent - 0.5);
        _fades.Follow(Width, !layout.Fits, edges);
        var s = place.Scale;
        var left = Math.Max(0, (int)Math.Floor((StageX - ReachSides) * s));
        var right = Math.Min(place.Size.W, (int)Math.Ceiling((StageX + Width + ReachSides) * s));
        Window.SetRegion(new Rect(left, 0, right - left, (int)Math.Ceiling(ReachDown * s)));
    }

    /// <summary>Paints the chrome and the veil in the theme, with the user's frame.</summary>
    public void Paint(BoardTheme theme, Frame frame)
    {
        Scene.Chrome.Paint(theme, frame);
        Scene.PaintVeil(theme);
    }

    /// <summary>Shows the window at <paramref name="place"/>, the board folded and ready to come down.</summary>
    public void Show(BoardPlace place, bool reduced)
    {
        Hinge.Fold(reduced);
        Window.ShowAt(place);
    }

    /// <summary>Hides the window, the board laid flat so the compositor keeps nothing for it.</summary>
    public void Hide()
    {
        Window.Hide();
        Keyframer.CancelAll();
        Hinge.Flatten();
    }

    public void Dispose()
    {
        Keyframer.CancelAll();
        _target.Root = null;
        _target.Dispose();
        Window.Dispose();
        Compositor.Dispose();
    }
}
