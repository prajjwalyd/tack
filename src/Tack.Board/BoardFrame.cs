using Tack.Board.Drawing;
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
using Tack.Core.Pinboard.Words;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;

namespace Tack.Board;

/// <summary>
/// The board's frame, everything made at once on a reveal without a GPU
/// device: the compositor, the window and its composition target, and the
/// visual tree with its colours and gradients (the felt, the frame, the
/// shades, the veil), with the hinge to swing it, and the input window over
/// it. About a dozen ms, so the board starts to come down before
/// its devices exist. Released whole. UI thread only.
/// </summary>
sealed class BoardFrame : IDisposable
{
    /// <summary>
    /// How far past the board its drawing reaches, logical px: the wide drop
    /// shadow (45 px past the sides) and the swing's overshoot, and down as far
    /// as the tip's own shadow (258 px below the edge). The window's region is
    /// the board and this, so all of it is drawn. The pointer is the board's
    /// only over the board and its lift margin, the input window's region.
    /// </summary>
    const double ReachSides = 56;
    const double ReachDown = 264;

    readonly DesktopWindowTarget _target;
    readonly RailFades _fades;
    readonly CorkSlide _cork;
    CornerTips? _tips;
    bool _darkTip;
    DropCue? _cue;
    int _unkept;
    Rect? _tip;
    bool _whole;
    double? _undoWidth;
    double? _noticeFoot;

    BoardFrame(BoardPlace place, MotionClock clock, Input.WindowInput input)
    {
        Compositor = new Compositor();
        Window = new BoardWindow(place);
        Input = new InputWindow(Window.Handle, place, input);
        _target = CompositionInterop.CreateTarget(Compositor, Window.Handle);
        Scene = new BoardScene(Compositor);
        _target.Root = Scene.Root;
        Keyframer = new Keyframer(Compositor);
        Hinge = new Hinge(Keyframer, Scene.Stage, Scene.Board, Scene.Veil);
        Kit = new Prints.MotionKit(Keyframer, clock);
        Views = new PrintViews(Scene, Compositor, Kit);
        _fades = new RailFades(Scene, clock);
        // While the cork glides, the rail is clipped at its drawn sides and the window draws as wide.
        _cork = new CorkSlide(Scene.Chrome, on => { _fades.Glide(on); DrawRegion(); });
        Hint = new HintCard(Compositor, Scene.Board, Scene.Veil);
        Broom = new Feedback.CornerButton(Compositor, Scene.Board, Scene.Veil, Scene.Chrome.Width, Icon.Broom);
        Update = new Feedback.CornerButton(Compositor, Scene.Board, Scene.Veil, Scene.Chrome.Width, Icon.Update);
        Place = place;
    }

    public Compositor Compositor { get; }

    public BoardWindow Window { get; }

    /// <summary>Where the board takes the pointer and drops.</summary>
    public InputWindow Input { get; }

    /// <summary>The drop cue, made the first time a drag comes over the board.</summary>
    public DropCue Cue => _cue ??= new DropCue(Scene, Kit);

    /// <summary>What the prints' looks move with.</summary>
    public Prints.MotionKit Kit { get; }

    public BoardScene Scene { get; }

    public Keyframer Keyframer { get; }

    public Hinge Hinge { get; }

    public PrintViews Views { get; }

    /// <summary>The empty board's card.</summary>
    public HintCard Hint { get; }

    /// <summary>Draws the cards that carry pictures of their own, the hint, the broom and the drop cue's label, with <paramref name="painting"/>.</summary>
    public void PaintCards(Prints.Painting? painting)
    {
        Hint.Paint(painting);
        Broom.Paint(painting);
        Update.Paint(painting);
        _cue?.PaintLabel(painting);
    }

    /// <summary>The broom in the felt's corner: Clear board.</summary>
    public Feedback.CornerButton Broom { get; }

    /// <summary>The broom shows while <paramref name="unkept"/> prints are there to clear, its tooltip saying how many.</summary>
    public void ShowBroom(int unkept)
    {
        _unkept = unkept;
        Broom.Show(unkept > 0);
        Update.Show(UpdateLabel is not null, Broom.Shown);
        TipButtons();
    }

    public Feedback.CornerButton Update { get; }
    public string? UpdateLabel { get; private set; }

    public void ShowUpdate(string? label)
    {
        UpdateLabel = label;
        Update.Show(label is not null, Broom.Shown);
        TipButtons();
    }

    public LogicalRect BroomRect => ButtonRect(Broom);
    public LogicalRect UpdateRect => ButtonRect(Update);

    LogicalRect ButtonRect(Feedback.CornerButton button) => button.At(Width) is var (x, y)
        ? new LogicalRect(StageX + x, y - BoardMetrics.TopHidden, BoardHits.ButtonSize, BoardHits.ButtonSize)
        : default;

    /// <summary>
    /// The notice offers Undo for a clear of a board this wide (null: no
    /// Undo): the board takes the pointer down past the slip, and as wide as
    /// it was before the clear, so the pointer can go there without the board
    /// tucking while the row closes up.
    /// </summary>
    public double? UndoWidth
    {
        get => _undoWidth;
        set
        {
            _undoWidth = value;
            Input.SetRegion(PointerRect, _tip);
        }
    }

    /// <summary>How far down the window the notice slip reaches, logical px, while it shows: the window
    /// draws at least that far, and while it offers Undo the board takes the pointer that far.</summary>
    public double? NoticeFoot
    {
        get => _noticeFoot;
        set
        {
            _noticeFoot = value;
            DrawRegion();
            Input.SetRegion(PointerRect, _tip);
        }
    }

    /// <summary>Where the tip slip is (physical px relative to the window), while it shows: the board takes the pointer there too.</summary>
    public Rect? Tip
    {
        get => _tip;
        set
        {
            _tip = value;
            Input.SetRegion(PointerRect, value);
        }
    }

    /// <summary>Where the window is, or last was.</summary>
    public BoardPlace Place { get; private set; }

    /// <summary>The board's width, logical px.</summary>
    public double Width { get; private set; }

    /// <summary>
    /// The board on screen with its lift margin, physical px (Core's
    /// <see cref="RowLayout.BoardRect"/>): where it takes the pointer, and what
    /// a picture of it takes.
    /// </summary>
    public Rect BoardOnScreen => RowLayout.BoardRect(Place.LogicalWidth, Width, Place.Scale) is var r
        ? r with { X = Place.Position.X + r.X, Y = Place.Position.Y + r.Y }
        : default;

    /// <summary>The board's left edge on the window, logical px, on a whole pixel.</summary>
    public double StageX => Math.Round((Place.LogicalWidth - Width) / 2 * Place.Scale) / Place.Scale;

    /// <summary>Where the window takes the pointer, physical px relative to it (Core's <see cref="RowLayout.BoardRect"/>).</summary>
    public Rect PointerRect => RowLayout.BoardRect(Place.LogicalWidth, Math.Max(Width, _undoWidth ?? 0), Place.Scale) is var rect && _undoWidth is not null
        ? rect with { H = (int)Math.Ceiling(Math.Max(BoardMetrics.BoardHeight, _noticeFoot ?? 0) * Place.Scale) }
        : rect;

    /// <summary>Makes the frame for a board at <paramref name="place"/>, its window hidden.</summary>
    public static BoardFrame Make(BoardPlace place, MotionClock clock, Input.WindowInput input)
    {
        DispatcherThread.Ensure();
        return new BoardFrame(place, clock, input);
    }

    /// <summary>
    /// Lays the frame out for <paramref name="row"/> at <paramref name="place"/>:
    /// sizes, the regions and the clip, the prints gliding and the cork sliding
    /// over <paramref name="glideMs"/> (null: at once). The scroller places the track and the fades.
    /// </summary>
    public void Layout(PrintRow row, BoardPlace place, double? glideMs)
    {
        Place = place;
        var layout = row.Current;
        var before = Width;
        Width = layout.BoardWidth;
        Scene.Layout(place.LogicalWidth, Width, place.Scale);
        Hinge.Aim(Width);
        Views.Place(row, glideMs);
        _cork.Resize(before, Width, glideMs);
        Hint.Fit(Width);
        DrawRegion();
        Input.SetRegion(PointerRect, _tip);
        TipButtons();
    }

    /// <summary>The rail is clipped and faded where the row overflows, on the <paramref name="edges"/> with more to see; a side going off goes <paramref name="offInMs"/> from now.</summary>
    public void Fades(bool overflows, ScrollEdges edges, double offInMs = 0) => _fades.Follow(Width, overflows, edges, offInMs);

    /// <summary>
    /// Draws the whole window while <paramref name="whole"/> (a flight in the
    /// air, seen all the way from where it was taken), else the board and
    /// what reaches past it.
    /// </summary>
    public void DrawWhole(bool whole)
    {
        if (_whole != whole)
        {
            _whole = whole;
            DrawRegion();
        }
    }

    /// <summary>The board and what reaches past it, as wide as the cork is drawn while it glides narrower (the window shrinks once it has), and as deep as the notice hangs.</summary>
    void DrawRegion()
    {
        var s = Place.Scale;
        var past = (_cork.Widest - Width) / 2 + ReachSides;
        var left = Math.Max(0, (int)Math.Floor((StageX - past) * s));
        var right = Math.Min(Place.Size.W, (int)Math.Ceiling((StageX + Width + past) * s));
        Window.SetRegion(_whole ? new Rect(0, 0, Place.Size.W, Place.Size.H) : new Rect(left, 0, right - left, (int)Math.Ceiling(Math.Max(ReachDown, _noticeFoot ?? 0) * s)));
    }

    /// <summary>Paints the chrome and the veil in the theme, with the user's frame.</summary>
    public void Paint(BoardTheme theme, Frame frame)
    {
        Scene.Chrome.Paint(theme, frame);
        Scene.PaintVeil(theme);
        _darkTip = theme.IsDark && !theme.IsHighContrast;
        _tips?.Paint(_darkTip);
    }

    /// <summary>Shows the window at <paramref name="place"/>, the board folded and ready to come down <paramref name="way"/>.</summary>
    public void Show(BoardPlace place, RevealWay way)
    {
        Hinge.Fold(way);
        Scene.Root.IsVisible = true;
        Window.ShowAt(place);
        Input.ShowAt(place);
    }

    /// <summary>
    /// Hides the window, the board laid flat so the compositor keeps nothing
    /// for it, and nothing drawn: the window leaves the screen a frame or so
    /// after it is told, and the flat board would flash down in that frame.
    /// </summary>
    public void Hide()
    {
        Scene.Root.IsVisible = false;
        _tips?.Pop();
        Input.Hide();
        Window.Hide();
        Keyframer.CancelAll();
        _cue?.Settle();
        _cork.Settle();
        Hint.Settle(Keyframer);
        Hinge.Flatten();
    }

    /// <summary>Follow the visible buttons as the board moves or the broom comes and goes.</summary>
    void TipButtons()
    {
        if (_tips is null)
        {
            if (!Broom.Shown && !Update.Shown)
            {
                return;
            }
            _tips = new CornerTips(Input.Handle);
            _tips.Paint(_darkTip);
        }
        var s = Place.Scale;
        Rect Pixels(LogicalRect at) => new((int)Math.Floor(at.X * s), (int)Math.Floor(at.Y * s),
            (int)Math.Ceiling(at.W * s), (int)Math.Ceiling(at.H * s));
        _tips.Follow(CornerTips.Broom, Broom.Shown ? Pixels(BroomRect) : null, ClearLabels.Tip(_unkept));
        _tips.Follow(CornerTips.Update, Update.Shown ? Pixels(UpdateRect) : null, UpdateLabel ?? string.Empty);
    }

    public void Dispose()
    {
        Keyframer.CancelAll();
        Hint.Dispose();
        _target.Root = null;
        _target.Dispose();
        _tips?.Dispose();
        Input.Dispose();
        Window.Dispose();
        Compositor.Dispose();
    }
}
