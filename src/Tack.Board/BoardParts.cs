using Tack.Board.Access;
using Tack.Board.Feedback;
using Tack.Board.Keys;
using Tack.Board.Motion;
using Tack.Board.Row;
using Tack.Core.Pinboard.Input;
using Tack.Core.Reveal;

namespace Tack.Board;

/// <summary>
/// The board's motion and feedback parts, made once: the sounds and the
/// announcer, the notice and the tip, the swings, the breeze, the leaving, the
/// print motions, the flights and the arrivals, the keep's hold on new orders
/// and the reorder lift, a print carried along the row, the keyboard and the
/// screen readers' tree. Each is told what it needs by
/// <see cref="BoardChanges"/> and <see cref="CompositionBoard"/>. UI thread
/// only.
/// </summary>
sealed class BoardParts
{
    readonly BoardContext _board;
    string? _updateLabel;

    /// <param name="hint">Shows the empty board's card again if the board is empty, as its layout does.</param>
    public BoardParts(BoardContext board, Action<IReadOnlyList<string>> applyOrder, Action hint)
    {
        _board = board;
        Sounds = new Sounds(board);
        Announcer = new Announcer(board);
        Tip = new TipSlip(board);
        Notice = new NoticeSlip(board, Announcer, Tip);
        Tip.Moved += Notice.Rehang;
        Swings = new Swings(board);
        Gusts = new Gusts(board);
        Leaving = new Leaving(board, Sounds);
        Motions = new PrintMotions(board, Sounds, Swings);
        Arrivals = new Arrivals(board, Motions, Tip.Show);
        Flights = new Flights(board, Motions, Arrivals.PinOn, Tip.Show);
        Arrivals.Flights = Flights;
        Replay = new RevealReplay(board, Motions, Gusts);
        Blank = new BlankCard(board, Flights, Leaving, Motions, Swings, hint);
        FlightPreview = new FlightPreview(board, Flights, Arrivals, Blank);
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

    /// <summary>Shows the available update across reveals, or removes the button when the offer ends.</summary>
    public void ShowUpdate(string? label, Action open)
    {
        _board.OpenUpdates = label is null ? null : open;
        if (_updateLabel == label)
        {
            return;
        }
        _updateLabel = label;
        _board.Frame?.Buttons.Update.Show(label);
        if (label is null)
        {
            Keyboard.Focus.Leave(KeyStop.Update);
        }
        Access.RowChanged();
    }

    /// <summary>A new frame: Update shows on it if a version is ready, and the keyboard and screen readers follow its prints.</summary>
    public void Made(BoardFrame frame)
    {
        frame.Buttons.Update.Show(_updateLabel);
        frame.Views.Changed += (item, made) =>
        {
            if (made)
            {
                Keyboard.Focus.Woke(item);
            }
            Access.RowChanged();
        };
    }

    /// <summary>The keys, the roving focus and its ring.</summary>
    public BoardKeyboard Keyboard { get; }

    /// <summary>The board's tree for screen readers.</summary>
    public BoardAccess Access { get; }

    public Sounds Sounds { get; }

    /// <summary>What screen readers are told; the seam the board's provider will speak from.</summary>
    public Announcer Announcer { get; }

    public NoticeSlip Notice { get; }

    public TipSlip Tip { get; }

    public Swings Swings { get; }

    public Gusts Gusts { get; }

    public Leaving Leaving { get; }

    public PrintMotions Motions { get; }

    public Arrivals Arrivals { get; }

    public Flights Flights { get; }

    /// <summary>The Slide setting's preview on a board that was down: up and down again, the way it now goes.</summary>
    public RevealReplay Replay { get; }

    /// <summary>The flight preview's card on an empty board.</summary>
    public BlankCard Blank { get; }

    /// <summary>The flight's preview: a card flies in from the middle of the screen.</summary>
    public FlightPreview FlightPreview { get; }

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
        Blank.Go();
        Swings.Clear();
        Leaving.ForgetAll();
        Lift.Settle();
        Motions.Rest();
        Sounds.Stop();
    }

    /// <summary>
    /// The app's preview of a motion setting just changed in Settings, the
    /// board down: the flight's flies a card onto it; the Slide setting's, on a
    /// board that was down already, folds it up and brings it down again the
    /// way it now goes (one just brought down shows that way as it comes).
    /// Nothing plays under reduced motion.
    /// </summary>
    public void Preview(MotionPreview preview, bool wasDown)
    {
        if (!_board.Revealed || _board.Reduced)
        {
            return;
        }
        if (preview == MotionPreview.Flight)
        {
            FlightPreview.Fly();
        }
        else if (preview == MotionPreview.Reveal && wasDown)
        {
            Replay.Play();
        }
    }

    /// <summary>
    /// Windows' "Animation effects" changed: with less motion every swing,
    /// breeze and fall stops where it is, a flight lands at once, each moved
    /// layer is put at rest and the notice simply shows; with full motion the
    /// breeze may blow again.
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
