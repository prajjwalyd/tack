using Tack.Board.Feedback;
using Tack.Board.Motion;
using Tack.Board.Row;

namespace Tack.Board;

/// <summary>
/// The board's motion and feedback parts, made once, as the XAML board's
/// parts: the sounds and the announcer, the notice and the tip, the swings,
/// the breeze, the leaving, the print motions, the flights and the arrivals,
/// the keep's hold on new orders and the reorder lift. Each is told what it
/// needs by <see cref="BoardChanges"/> and <see cref="CompositionBoard"/>. UI thread only.
/// </summary>
sealed class BoardParts
{
    public BoardParts(BoardContext board, Action<IReadOnlyList<string>> applyOrder)
    {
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
        Motions.HoldOrder += Order.Hold;
    }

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
}
