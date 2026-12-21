using Tack.Board.Access;
using Tack.Board.Feedback;
using Tack.Board.Input;
using Tack.Board.Prints;
using Tack.Core.Pinboard.Input;
using Tack.Core.Pinboard.Motion;
using Tack.Core.Pinboard.Words;

namespace Tack.Board.Row;

/// <summary>
/// A print carried along the row by the pointer (<see cref="RowDrags"/>): it
/// lifts to the reorder lift's height and is held under the pointer, as far
/// as its group reaches, while the group's other prints glide aside on the
/// slot glides to open its new place as it passes their middles. Near the
/// board's sides the row scrolls on a step at a time, each step heard from
/// the pointer's moves or the step's own end, and the print rides each glide
/// of the row on the same curve, so it stays under the pointer. Let go, it
/// glides into its place and settles, and the app, the phone and screen
/// readers hear the new order; given up, the row glides back as it was. No pin
/// changes colour while prints pass each other; let go in a new place, only
/// the carried print's pin changes if it matches a neighbour's (or, where two
/// pins of one colour meet in the gap it left, the right one, as ever). With
/// less motion it does not lift, and the others simply move. UI thread only.
/// </summary>
sealed class RowDrag : IRowDrag
{
    readonly BoardContext _board;
    readonly RowScroller _scroller;
    readonly ReorderLift _lift;
    readonly Announcer _announcer;
    readonly BoardAccess _access;
    PrintItem? _item;

    /// <summary>Where the print was grabbed, px from its left edge, and where the pointer is, logical px on the window.</summary>
    double _grab;
    double _x;

    /// <summary>The row's order and the print's place when the carry started, to go back to.</summary>
    IReadOnlyList<string> _before = [];
    int _from;

    public RowDrag(BoardContext board, ReorderLift lift, Announcer announcer, BoardAccess access)
    {
        (_board, _scroller, _lift, _announcer, _access) = (board, board.Input.Sight.Scroller, lift, announcer, access);
        // The print rides every glide of the row; one at a side that has ended may step on.
        _scroller.Heading += _ => Hold();
        _scroller.MovingChanged += moving =>
        {
            if (!moving)
            {
                Carry();
            }
        };
    }

    /// <summary>Lays the board out, gliding if asked; set once the board's layout is made.</summary>
    public Action<bool> Lay { get; set; } = _ => { };

    PrintRow Row => _board.Row;

    bool Animate => _board.Revealed && !_board.Reduced;

    public bool Start(PrintItem item, double grab, double x)
    {
        var (first, last) = Row.GroupOf(item);
        if (first == last || !Laid || _board.Wake(item) is null)
        {
            return false;
        }
        (_item, _grab, _x, _from) = (item, grab, x, Row.IndexOf(item));
        _before = [.. Row.Items.Select(each => each.Id)];
        _lift.Raise(item);
        Row.HoldPins();
        Carry();
        return true;
    }

    public void Moved(double x)
    {
        _x = x;
        Carry();
    }

    public void Drop()
    {
        if (_item is not { } item)
        {
            return;
        }
        var to = Row.IndexOf(item);
        var moved = to >= 0 && to != _from;
        if (moved)
        {
            PrintRow.Yield(item);
        }
        Settle(item, Seen(item, _scroller.Position));
        if (!moved)
        {
            return;
        }
        _board.Actions.Move(item.Id, to);
        _access.RowChanged();
        _announcer.Say(Labels.Moved(to + 1, Row.Items.Count));
    }

    public void Cancel()
    {
        if (_item is not { } item)
        {
            return;
        }
        var seen = Laid && !item.Leaving ? Seen(item, _scroller.Position) : item.X;
        if (Row.Order(_before))
        {
            Lay(true);
        }
        Settle(item, seen);
    }

    /// <summary>The row as laid out is the row as it is: a print gone is out of its layout only once its gap closes.</summary>
    bool Laid => Row.Current.Count == Row.Items.Count;

    /// <summary>The print's group opens its new place under it, the print is held under the pointer, and near a side the row steps on.</summary>
    void Carry()
    {
        if (_item is not { } item || !Laid || _board.Frame is not { } frame)
        {
            return;
        }
        var (first, last) = Row.GroupOf(item);
        var index = Row.IndexOf(item);
        var to = RowDrags.Target(Row.Current, index, Seen(item, _scroller.Position), first, last);
        if (to != index)
        {
            Row.Move(item, to);
            Lay(true);
        }
        Hold();
        var way = RowDrags.Edge(_x, frame.StageX, Row.Current.BoardWidth);
        if (way != 0 && !_scroller.Moving)
        {
            // Heard again as the step ends, the pointer still or not.
            _scroller.Nudge(way * RowDrags.EdgeStepPx);
        }
    }

    /// <summary>Holds the print's slot under the pointer where the row shows now, and rides the row's glide, if it glides, to where it heads.</summary>
    void Hold()
    {
        if (_item is not { } item || !Laid || item.View is not { } view || _board.Keyframer is not { } keyframer)
        {
            return;
        }
        keyframer.Set(view.Slot, Channel.X, Seen(item, _scroller.Position) - item.X);
        if (_scroller.Glide is { } glide)
        {
            keyframer.Transition(view.Slot, Channel.X, Seen(item, glide.Target) - item.X, glide.Ms, glide.Easing);
        }
    }

    /// <summary>Where the print's left edge is seen in the row (as the row's places are) with the row scrolled to <paramref name="scroll"/>: under the pointer, as far as its group reaches.</summary>
    double Seen(PrintItem item, double scroll)
    {
        var stage = _board.Frame?.StageX ?? 0;
        var left = _x - stage - Row.Current.BoardWidth / 2 + scroll - _grab;
        var (first, last) = Row.GroupOf(item);
        return RowDrags.Within(Row.Current, Row.IndexOf(item), left, first, last);
    }

    /// <summary>The carry is over: the print, seen at <paramref name="seen"/>, glides into its place and settles from its lift, and the pins clash no more.</summary>
    void Settle(PrintItem item, double seen)
    {
        _item = null;
        Row.ReleasePins();
        if (!item.Leaving)
        {
            _board.Frame?.Views.Let(item, seen, Animate ? _board.Clock.LayoutMs : null);
        }
        _lift.Lower(item);
    }
}
