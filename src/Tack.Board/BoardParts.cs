using Tack.Board.Access;
using Tack.Board.Feedback;
using Tack.Board.Keys;
using Tack.Board.Motion;
using Tack.Board.Row;

namespace Tack.Board;

/// <summary>
/// The board's motion and feedback parts, made once, as the XAML board's
/// parts: the sounds and the announcer, the notice and the tip, the swings,
/// the breeze, the leaving, the print motions, the flights and the arrivals,
/// the keep's hold on new orders and the reorder lift, a print carried along
/// the row, the keyboard and the screen readers' tree. Each is told what it
/// needs by <see cref="BoardChanges"/> and <see cref="CompositionBoard"/>. UI thread only.
/// </summary>
sealed class BoardParts
{
    readonly BoardContext _board;

    public BoardParts(BoardContext board, Action<IReadOnlyList<string>> applyOrder)
    {
        _board = board;
        Sounds = new Sounds(board);
        Announcer = new Announcer(board);
        Notice = new NoticePill(board, Announcer);
        Tip = new TipSlip(board);
        Swings = new Swings(board);
        Gusts = new Gusts(board);
        Leaving = new Leaving(board, Sounds);
        Motions = new PrintMotions(board, Sounds, Swings);
        Arrivals = new Arrivals(board, Motions, Tip.Show);
        Flights = new Flights(board, Motions, Arrivals.PinOn, Tip.Show);
        Arrivals.Flights = Flights;
        Order = new OrderHold(board, applyOrder);
        Lift = new ReorderLift(board);
        Clearing = new Clearing(board, Notice, Announcer, Order);
        Motions.HoldOrder += Order.Hold;
        Keyboard = new BoardKeyboard(board, Tip, Notice, new KeyboardMove(board, applyOrder, Announcer));
        Access = new BoardAccess(board, Keyboard, Tip, Notice, Announcer);
        Drag = new RowDrag(board, Lift, Announcer, Access);
        board.Input.Keys = Keyboard;
        board.Input.Access = Access;
        board.Input.Pointer.Drags.Row = Drag;
    }

    /// <summary>The keys, the roving focus and its ring.</summary>
    public BoardKeyboard Keyboard { get; }

    /// <summary>The board's tree for screen readers.</summary>
    public BoardAccess Access { get; }

    public Sounds Sounds { get; }

    /// <summary>What screen readers are told; the seam the board's provider will speak from.</summary>
    public Announcer Announcer { get; }

    public NoticePill Notice { get; }

    public TipSlip Tip { get; }

    public Swings Swings { get; }

    public Gusts Gusts { get; }

    public Leaving Leaving { get; }

    public PrintMotions Motions { get; }

    public Arrivals Arrivals { get; }

    public Flights Flights { get; }

    /// <summary>The app's new orders, held back while a keep press is seen.</summary>
    public OrderHold Order { get; }

    public ReorderLift Lift { get; }

    /// <summary>A print carried along the row by the pointer.</summary>
    public RowDrag Drag { get; }

    /// <summary>Clear board: the prints falling, and Undo hanging them back.</summary>
    public Clearing Clearing { get; }

    /// <summary>The board has folded up and hidden: every motion stops and every layer is put back at rest.</summary>
    public void Hidden()
    {
        Swings.Clear();
        Leaving.ForgetAll();
        Lift.Settle();
        Motions.Rest();
        Sounds.Stop();
    }

    /// <summary>
    /// Windows' "Animation effects" changed, as the XAML board followed them:
    /// with less motion every swing, breeze and fall stops where it is, a
    /// flight lands at once, each moved layer is put at rest and the notice
    /// simply shows; with full motion the breeze may blow again.
    /// </summary>
    public void ReducedChanged()
    {
        if (_board.Frame is not { } frame || frame.Kit.Reduced == _board.Reduced)
        {
            return;
        }
        frame.Kit.Reduced = _board.Reduced;
        if (!_board.Reduced)
        {
            Gusts.Start();
            return;
        }
        Gusts.Stop();
        Swings.Clear();
        Leaving.ForgetAll();
        // Grounded first, so the layers a flight moved are put at rest too.
        Flights.Ground();
        Motions.Rest();
        Notice.ReducedChanged();
    }
}
