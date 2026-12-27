using Tack.Board.Prints;
using Tack.Board.Row;
using Tack.Core.Pinboard.Input;
using Tack.Windows.Input;

namespace Tack.Board.Input;

/// <summary>
/// What the pointer can see of the board: whether it is down, the row and
/// where it is scrolled, the frame's place and scale, which print is hovered
/// or dragged out, and what is under a point (<see cref="BoardHits"/> on the
/// row as it shows now, the hovered print's buttons where its card is
/// headed). The board keeps it current. UI thread only.
/// </summary>
sealed class BoardSight(PrintRow row, RowScroller scroller)
{
    public PrintRow Row { get; } = row;

    public RowScroller Scroller { get; } = scroller;

    /// <summary>The board's frame while it is made.</summary>
    public BoardFrame? Frame { get; set; }

    /// <summary>The board is down (or coming down): it takes presses and the wheel.</summary>
    public bool Revealed { get; set; }

    /// <summary>The print whose file is being dragged out, if any: it is never hovered, and the board takes no drop.</summary>
    public string? DraggingId { get; set; }

    /// <summary>The print with the hover look, if any.</summary>
    public PrintItem? Hovered { get; set; }

    /// <summary>What the board draws with now, for captions; null until the devices are ready.</summary>
    public Func<Painting?> Painting { get; set; } = () => null;

    /// <summary>The board's colours, once it has them.</summary>
    public Func<Theme.BoardTheme?> Theme { get; set; } = () => null;

    public bool Reduced => Frame?.Kit.Reduced ?? false;

    /// <summary>A point on the window in physical px, in logical px.</summary>
    public (double X, double Y) Logical(int x, int y) => Frame is { } frame ? (x / frame.Place.Scale, y / frame.Place.Scale) : (x, y);

    /// <summary>What is under (<paramref name="x"/>, <paramref name="y"/>), logical px on the window.</summary>
    public BoardHit Hit(double x, double y)
    {
        if (Frame is not { } frame)
        {
            return BoardHit.Outside;
        }
        var buttons = Hovered is { View: { ButtonsShown: true } } hovered ? Row.IndexOf(hovered) : -1;
        var pose = Hovered?.View?.Pose ?? default;
        return BoardHits.At(Row.Current, frame.StageX, Scroller.Position, x, y, buttons, pose);
    }

    /// <summary>(<paramref name="x"/>, <paramref name="y"/>), logical px on the window, from the top left of <paramref name="item"/>'s slot.</summary>
    public (double X, double Y) InSlot(PrintItem item, double x, double y)
    {
        if (Frame is not { } frame || Row.IndexOf(item) is var index && index < 0)
        {
            return (item.W / 2, item.H / 2);
        }
        var (left, top) = BoardHits.SlotOrigin(Row.Current, frame.StageX, Scroller.Position, index);
        return (x - left, y - top);
    }

    /// <summary>A wheel step of <paramref name="delta"/> 120ths of a notch scrolls the row (a touchpad's own, never a zoom with Ctrl).</summary>
    public void Wheel(int delta, bool horizontal, bool touchpad, bool control)
    {
        if (control || Frame is not { } frame)
        {
            return;
        }
        var turn = ScrollWheel.FromWindows(delta, horizontal, WheelSettings.Lines(horizontal), touchpad, pageWidth: frame.Width);
        Scroller.Wheel(turn, Revealed, Reduced);
    }

    /// <summary>Where <paramref name="item"/>'s menu opens from the keyboard: its bottom-left corner on the window, physical px.</summary>
    public (int X, int Y)? MenuPoint(PrintItem item)
    {
        var index = Row.IndexOf(item);
        if (Frame is not { } frame || index < 0 || index >= Row.Current.Count)
        {
            return null;
        }
        return Row.Current.MenuPoint(index, Scroller.Position, frame.Place.LogicalWidth, frame.Place.Scale);
    }

    /// <summary>The middle of print <paramref name="index"/> as the row shows now, physical px on the window; null for none.</summary>
    public (int X, int Y)? PrintPoint(int index)
    {
        if (Frame is not { } frame || index < 0 || index >= Row.Current.Count)
        {
            return null;
        }
        var (left, top) = BoardHits.SlotOrigin(Row.Current, frame.StageX, Scroller.Position, index);
        var entry = Row.Current.Entries[index];
        return ((int)Math.Round((left + entry.Width / 2) * frame.Place.Scale), (int)Math.Round((top + entry.Height / 2) * frame.Place.Scale));
    }

    /// <summary>The print a hit is on, if any.</summary>
    public PrintItem? ItemOf(BoardHit hit) => hit.OnPrint && hit.Index < Row.Items.Count ? Row.Items[hit.Index] : null;

    /// <summary>The print with id <paramref name="id"/>, if it is on the board.</summary>
    public PrintItem? Find(string id) => Row.Find(id);

    /// <summary>The tip slip, while it shows: its close button takes the pointer.</summary>
    public Feedback.TipSlip? Tip { get; set; }

    /// <summary>The notice slip: its Undo takes the pointer while it is offered.</summary>
    public Feedback.NoticeSlip? Notice { get; set; }

    /// <summary>Presses one of the board's buttons (the tip's close, the broom, Update, Undo), as a click on it does.</summary>
    public Func<KeyStop, bool> Press { get; set; } = _ => false;

    /// <summary>Told when a press starts holding the pointer, and when it no longer does.</summary>
    public Action<bool> Held { get; set; } = _ => { };

    /// <summary>Keeps the pointer for a press until released (<paramref name="on"/> false), wherever it goes.</summary>
    public void Capture(bool on)
    {
        if (Frame?.Input is not { } input)
        {
            Held(false);
            return;
        }
        if (on)
        {
            input.Capture();
        }
        else
        {
            input.Release();
        }
        Held(on);
    }
}
