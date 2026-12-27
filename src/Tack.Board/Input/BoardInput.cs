using System.Runtime.InteropServices.Marshalling;
using Tack.Board.Prints;
using Tack.Board.Row;
using Tack.Core.Diagnostics;
using Tack.Core.Threading;
using Tack.Services.Pinboard;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Ole;

namespace Tack.Board.Input;

/// <summary>
/// Everything the board takes in: the pointer (<see cref="BoardPointer"/>),
/// drops (<see cref="BoardDrop"/>, registered with OLE on each frame's input
/// window) and dragging prints out (<see cref="PrintDragOut"/>), over what
/// the pointer can see (<see cref="BoardSight"/>). The board tells it what
/// the app says (a copy, a drag, a print gone); it acts through
/// <see cref="IBoardActions"/>. UI thread only.
/// </summary>
sealed unsafe class BoardInput : IDisposable
{
    readonly BoardDrop _drop;
    readonly IBoardActions _actions;
    readonly void* _target;
    nint _registered;
    Core.Geometry.Rect? _sentRect;

    public BoardInput(PrintRow row, RowScroller scroller, IBoardActions actions, IUiQueue ui)
    {
        _actions = actions;
        Sight = new BoardSight(row, scroller) { Held = actions.Pressing };
        Pointer = new BoardPointer(Sight, actions, ui, new PrintDragOut(Sight, actions, ui));
        Taker = new ButtonPointer(Pointer, Sight);
        _drop = new BoardDrop(Sight, actions, ui);
        scroller.MovingChanged += Pointer.ScrollChanged;
        // OLE's drag and drop needs OLE on this thread, beyond the apartment the compositor made; already set up is fine.
        _ = PInvoke.OleInitialize(null);
        _target = ComInterfaceMarshaller<IOleDropTarget>.ConvertToUnmanaged(new BoardDropTarget(_drop));
    }

    public BoardSight Sight { get; }

    public BoardPointer Pointer { get; }

    /// <summary>What the input window hands the pointer to: the board's buttons first (the tip's close, the broom, Update, Undo), then the board.</summary>
    public ButtonPointer Taker { get; }

    /// <summary>The keyboard, once the board has made it.</summary>
    public IBoardKeys? Keys { get; set; }

    /// <summary>The screen-reader tree, once the board has made it.</summary>
    public IAccessServer? Access { get; set; }

    /// <summary>What each new frame's input window hands on.</summary>
    public WindowInput Window => new(Taker, Keys ?? throw new InvalidOperationException("no keyboard yet"),
        Access ?? throw new InvalidOperationException("no screen-reader tree yet"));

    /// <summary>A short message from the board itself ("Can't pin that image").</summary>
    public event Action<string>? Said
    {
        add => _drop.Said += value;
        remove => _drop.Said -= value;
    }

    /// <summary>The drop cue covers the board, or no longer does (and whether something was dropped).</summary>
    public event Action<bool, bool>? Covered
    {
        add => _drop.Covered += value;
        remove => _drop.Covered -= value;
    }

    /// <summary>A drag from another app left the board, or was given up over it.</summary>
    public event Action? DragLeft
    {
        add => _drop.Left += value;
        remove => _drop.Left -= value;
    }

    /// <summary>A new frame: the pointer and drops come through its input window.</summary>
    public void Attach(BoardFrame frame)
    {
        Sight.Frame = frame;
        var hr = PInvoke.RegisterDragDrop((HWND)frame.Input.Handle, (IDropTarget*)_target);
        if (hr.Succeeded)
        {
            _registered = frame.Input.Handle;
        }
        else
        {
            DevTrace.Write($"board: drops cannot be taken: 0x{hr.Value:x}");
        }
    }

    /// <summary>The frame is about to go.</summary>
    public void Detach()
    {
        if (_registered != 0)
        {
            PInvoke.RevokeDragDrop((HWND)_registered);
            _registered = 0;
        }
        Sight.Frame = null;
        Sight.Hovered = null;
    }

    /// <summary>The board comes down (true) or starts going up (false): nothing waits or stays hovered while it goes.</summary>
    public void Revealed(bool down)
    {
        var was = Sight.Revealed;
        Sight.Revealed = down;
        if (down)
        {
            _sentRect = null;
            return;
        }
        if (was)
        {
            Pointer.Tucking();
            _drop.Tucking();
            Sight.Scroller.Halt();
            if (Sight.Frame is { } frame)
            {
                frame.Kit.Revealed = false;
            }
        }
    }

    /// <summary>The frame was laid out: the app hears where the board takes the pointer, when that changed while it is down.</summary>
    public void Laid(BoardFrame frame)
    {
        if (Sight.Revealed && frame.PointerRect != _sentRect)
        {
            _sentRect = frame.PointerRect;
            _actions.SetBoardRect(_sentRect);
        }
    }

    /// <summary>The app marked the print's file as dragged out.</summary>
    public void DragStarted(string id)
    {
        Sight.DraggingId = id;
        if (Sight.Find(id) is { } item)
        {
            Pointer.DragStarted(item);
        }
        _drop.Tucking();
    }

    public void DragEnded(string id)
    {
        if (Sight.DraggingId == id)
        {
            Sight.DraggingId = null;
        }
        Pointer.DragEnded(id, Sight.Find(id));
    }

    /// <summary>Prints left the board.</summary>
    public void Removed(IEnumerable<PrintItem> gone)
    {
        foreach (var item in gone)
        {
            Pointer.Removed(item);
        }
    }

    public void Dispose()
    {
        Detach();
        ComInterfaceMarshaller<IOleDropTarget>.Free(_target);
    }
}
