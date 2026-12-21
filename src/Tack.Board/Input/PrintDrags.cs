using Tack.Board.Prints;
using Tack.Core.Pinboard.Input;
using Tack.Windows.Input;

namespace Tack.Board.Input;

/// <summary>
/// A press on a print that moved past the drag distance, split as
/// <see cref="RowDrags"/> says: more sideways than up or down, the print is
/// carried along the row (<see cref="Row"/>); any other way, its file is
/// dragged out to another app at once, as it always was (<see cref="PrintDragOut"/>).
/// Carried along the row, it becomes that drag out the moment the pointer
/// leaves the board or goes well above or below where it was pressed: the
/// print goes back to its place, and its file follows the pointer, held where
/// it was grabbed. Esc (heard on the pointer's next move, as OLE's drag
/// hears it, since the board seldom has the keyboard), a tuck, or the pointer
/// taken away gives the carry up. UI thread only.
/// </summary>
sealed class PrintDrags(BoardSight sight, PrintDragOut drag, HoverLook hover)
{
    PrintItem? _item;
    double _pressedY;
    (double X, double Y) _grab;

    /// <summary>What carries a print along the row, once the board has made it.</summary>
    public IRowDrag? Row { get; set; }

    /// <summary>A print is carried along the row: the pointer is the carry's until the button comes up.</summary>
    public bool Along => _item is not null;

    /// <summary>The press on <paramref name="item"/> at <paramref name="pressed"/> has moved to <paramref name="at"/> (logical px on the window), past the drag distance.</summary>
    public void Start(PrintItem item, (double X, double Y) pressed, (double X, double Y) at)
    {
        var grab = sight.InSlot(item, at.X, at.Y);
        if (RowDrags.AlongRow(at.X - pressed.X, at.Y - pressed.Y) && Row is { } row && row.Start(item, grab.X, at.X))
        {
            (_item, _pressedY, _grab) = (item, pressed.Y, grab);
            hover.Leave(item);
            return;
        }
        Out(item, grab);
    }

    /// <summary>The pointer moved to (<paramref name="x"/>, <paramref name="y"/>) with a print carried along the row.</summary>
    public void Moved(double x, double y)
    {
        if (_item is not { } item)
        {
            return;
        }
        if (Pointer.EscapeHeld())
        {
            Cancel();
            return;
        }
        if (RowDrags.Leaves(sight.Hit(x, y), y - _pressedY))
        {
            Cancel();
            Out(item, _grab);
            return;
        }
        Row?.Moved(x);
    }

    /// <summary>The button came up: a print carried along the row stays where it is.</summary>
    public void Released()
    {
        if (_item is not null)
        {
            _item = null;
            Row?.Drop();
        }
    }

    /// <summary>A print left the board: carried, the carry is given up.</summary>
    public void Forget(PrintItem item)
    {
        if (_item == item)
        {
            Cancel();
        }
    }

    /// <summary>The carry is given up, if there is one: the row goes back as it was.</summary>
    public void Cancel()
    {
        if (_item is not null)
        {
            _item = null;
            Row?.Cancel();
        }
    }

    void Out(PrintItem item, (double X, double Y) grab)
    {
        // OLE's drag takes the pointer from here.
        sight.Capture(false);
        drag.Start(item, grab);
    }
}
