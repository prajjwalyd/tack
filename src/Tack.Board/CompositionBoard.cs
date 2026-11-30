using System.Runtime.InteropServices;
using Tack.Board.Devices;
using Tack.Board.Hosting;
using Tack.Board.Input;
using Tack.Board.Row;
using Tack.Board.Theme;
using Tack.Core.Diagnostics;
using Tack.Core.Geometry;
using Tack.Core.Pinboard.Life;
using Tack.Core.Pinboard.Motion;
using Tack.Core.Prints;
using Tack.Core.Threading;
using Tack.Services.Pinboard;

namespace Tack.Board;

/// <summary>
/// The board drawn with the OS's compositor, no XAML: it costs nothing until
/// it is revealed, comes down frame first while a worker makes its devices,
/// draws its prints when they are ready, folds up on a tuck, stays warm for
/// the grace period and then lets go of everything (<see cref="BoardLife"/>
/// decides; this class does what it says). It takes the pointer, the wheel
/// and drops, and acts through <see cref="IBoardActions"/>; flights and the
/// notice come later. UI thread only.
/// </summary>
public sealed class CompositionBoard : IDisposable
{
    readonly IUiQueue _ui;
    readonly BoardOptions _options;
    readonly BoardLife _life = new();
    readonly MotionClock _clock = new();
    readonly PrintRow _row = new(Random.Shared);
    readonly IUiTimer _grace;
    readonly RevealTimer _timer = new();
    readonly RowScroller _scroller;
    readonly BoardInput _input;
    bool _revealed;
    readonly BoardPaint _paint;
    BoardPlace? _place;
    BoardFrame? _frame;

    public CompositionBoard(IUiQueue ui, IBoardActions actions, BoardOptions? options = null)
    {
        (_ui, _options) = (ui, options ?? new BoardOptions());
        _paint = new BoardPaint(ui, _options, _row);
        _paint.Changed += Paint;
        _scroller = new RowScroller(_row, _clock);
        _input = new BoardInput(_row, _scroller, actions, ui);
        _input.Sight.Painting = Painting;
        _input.Sight.Theme = () => _paint.Current;
        _input.Pointer.PointerLeft += () => PointerLeft?.Invoke();
        _input.Said += text => Said?.Invoke(text);
        _scroller.Heading += heading => _frame?.Views.Wake(_row, PrintViews.AheadShare, Theme(), Painting(), heading);
        _grace = ui.CreateTimer(_options.Grace ?? BoardLife.Grace, () => Do(_life.GraceOver()));
        _timer.Measured += line => Measured?.Invoke(line);
    }

    /// <summary>A measurement of a reveal ("commit kind=cold ms=12.3"), for development tools.</summary>
    public event Action<string>? Measured;

    /// <summary>The pointer left the board (and its lift margin): what the XAML board's click-through said.</summary>
    public event Action? PointerLeft;

    /// <summary>A short message from the board itself, for under it ("Can't pin that image").</summary>
    public event Action<string>? Said;

    public LifeState State => _life.State;

    /// <summary>The board's window while it is made, else 0.</summary>
    public nint Window => _frame?.Window.Handle ?? 0;

    /// <summary>The board on screen while its window shows, physical px.</summary>
    public Rect? BoardOnScreen => _life.OnScreen ? _frame?.BoardOnScreen : null;

    bool Reduced => _options.Reduced ?? !(_paint.Current?.AnimationsEnabled ?? true);

    /// <summary>The app's prints, in row order.</summary>
    public void SetPrints(IReadOnlyList<Print> prints)
    {
        var gone = _row.Set(prints);
        _input.Removed(gone);
        foreach (var item in gone)
        {
            _frame?.Views.Drop(item);
        }
        if (_frame is { } frame && _place is { } place)
        {
            Lay(frame, place, glide: _revealed && !Reduced);
            Paint();
        }
    }

    public void SetAppearance(BoardAppearance look)
    {
        _clock.SetScale(look.MotionScale);
        _paint.Appear(look, _frame);
    }

    /// <summary>The board comes down at <paramref name="place"/>.</summary>
    public void Reveal(BoardPlace place)
    {
        _place = _paint.Place = place;
        _revealed = true;
        _input.Revealed(true);
        if (_paint.Graphics is { Lost: true })
        {
            Do(_life.DeviceLost());
        }
        _timer.Start(_life.State);
        Do(_life.Reveal());
        if (_frame is { } frame)
        {
            _timer.Mark("sync");
            _timer.Commit(frame.Compositor, "commit");
        }
    }

    /// <summary>The board goes up; it hides once folded, and lets go of everything after the grace period.</summary>
    public void Tuck()
    {
        _revealed = false;
        _input.Revealed(false);
        Do(_life.Tuck());
    }

    /// <summary>The app put a print on the clipboard (the feed's PrintCopied): its check stamps on.</summary>
    public void Copied(string id) => _input.Copied(id);

    /// <summary>A print's file is being dragged out (the feed's PrintDragging): it peels off the board.</summary>
    public void DragStarted(string id) => _input.DragStarted(id);

    /// <summary>The drag is over (the feed's PrintDragEnded).</summary>
    public void DragEnded(string id) => _input.DragEnded(id);

    /// <summary>Ends the grace period now, as if it had run out (development tools, and memory pressure later).</summary>
    public void EndGrace() => Do(_life.GraceOver());

    /// <summary>Acts as if the GPU device were lost, to try the recovery (development tools).</summary>
    public void LoseDevice() => Do(_life.DeviceLost());

    public void Dispose()
    {
        _grace.Stop();
        ReleaseAll();
        _input.Dispose();
    }

    void Do(LifeEffects effects)
    {
        if (effects.HasFlag(LifeEffects.Release))
        {
            ReleaseAll();
        }
        if (effects.HasFlag(LifeEffects.StopGrace))
        {
            _grace.Stop();
        }
        if (effects.HasFlag(LifeEffects.MakeFrame))
        {
            MakeFrame();
        }
        if (effects.HasFlag(LifeEffects.MakeDevices))
        {
            StartDevices();
        }
        if (_frame is not { } frame)
        {
            return;
        }
        frame.Kit.Revealed = _revealed;
        frame.Kit.Reduced = Reduced;
        if (effects.HasFlag(LifeEffects.Show) && _place is { } place)
        {
            Lay(frame, place, glide: false);
            frame.Views.Wake(_row, PrintViews.AheadShare, Theme(), Painting());
            frame.Show(place, Reduced);
        }
        if (effects.HasFlag(LifeEffects.Place))
        {
            frame.Hinge.Down();
        }
        if (effects.HasFlag(LifeEffects.Open))
        {
            frame.Hinge.Open(_clock, Reduced);
            // The board swings into the light: every kept pin glints.
            foreach (var item in _row.Items)
            {
                item.View?.Glint();
            }
        }
        if (effects.HasFlag(LifeEffects.DrawPrints))
        {
            Draw();
        }
        if (effects.HasFlag(LifeEffects.Fold))
        {
            frame.Hinge.Close(_clock, Reduced, () => Do(_life.Folded()));
        }
        if (effects.HasFlag(LifeEffects.Hide))
        {
            frame.Hide();
            _scroller.Rest();
            frame.Views.Rest(_row);
        }
        if (effects.HasFlag(LifeEffects.StartGrace))
        {
            _grace.Start();
        }
    }

    BoardTheme Theme() => _paint.Theme();

    void MakeFrame()
    {
        var place = _place ?? BoardPlace.UnderPointer();
        _place = _paint.Place = place;
        var frame = BoardFrame.Make(place, _clock, _input.Pointer);
        _frame = frame;
        _input.Attach(frame);
        frame.Paint(Theme(), _paint.Look.Frame);
        _row.Layout(place.LogicalWidth);
        _scroller.Attach(frame);
        _scroller.Rest();
    }

    void StartDevices()
    {
        var order = DeviceOrder.For(_row, _frame, Theme(), _place ?? BoardPlace.UnderPointer());
        DeviceWorker.Start(_life.Generation, order, _ui, DevicesDone);
    }

    void DevicesDone(int generation, DeviceKit? kit, Exception? failure)
    {
        if (kit is null)
        {
            Do(_life.DevicesFailed(generation));
            return;
        }
        var effects = _life.DevicesReady(generation);
        if (effects.HasFlag(LifeEffects.DropDevices) || _frame is not { } frame)
        {
            kit.Dispose();
            return;
        }
        _paint.Graphics = new BoardGraphics(frame.Compositor, kit);
        Measured?.Invoke($"devices worker_ms={kit.Ms.Devices:F1} decode_ms={kit.Ms.Decode:F1}");
        Do(effects);
    }

    /// <summary>The devices are ready: the wool, the grain, and every print near the view drawn.</summary>
    void Draw()
    {
        if (_frame is not { } frame || _paint.Graphics is not { } graphics)
        {
            return;
        }
        try
        {
            frame.Scene.Chrome.SetArt(graphics.Art);
            Paint();
            graphics.Settle();
            _timer.Commit(frame.Compositor, "prints");
        }
        catch (COMException e) when (DeviceLoss.Is(e))
        {
            DevTrace.Write($"board: the device was lost while drawing: {e.Message}");
            Do(_life.DeviceLost());
        }
    }

    void Paint() => _paint.Paint(_frame, _life.OnScreen);

    /// <summary>Lays the row and the frame out, lets the scroller follow (<paramref name="glide"/> back from past a shorter row's end), and tells the app where the board takes the pointer.</summary>
    void Lay(BoardFrame frame, BoardPlace place, bool glide)
    {
        _row.Layout(place.LogicalWidth);
        frame.Layout(_row, place);
        _scroller.Relayout(glide);
        _input.Laid(frame);
    }

    Prints.Painting? Painting() => _paint.Painting();

    void ReleaseAll()
    {
        _input.Detach();
        _scroller.Attach(null);
        _frame?.Keyframer.CancelAll();
        PrintViews.Forget(_row);
        _paint.Graphics?.Dispose();
        _paint.Graphics = null;
        _frame?.Dispose();
        _frame = null;
        // The compositor's wrappers hold native objects until they are collected; an idle board would keep them for long.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
