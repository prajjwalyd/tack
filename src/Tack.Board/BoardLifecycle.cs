using System.Runtime.InteropServices;
using Tack.Board.Devices;
using Tack.Board.Hosting;
using Tack.Board.Prints;
using Tack.Board.Row;
using Tack.Core.Diagnostics;
using Tack.Core.Pinboard.Life;
using Tack.Core.Threading;

namespace Tack.Board;

/// <summary>
/// Does what <see cref="BoardLife"/> says: makes the frame at once on a
/// reveal while a worker makes the devices, draws the prints when they are
/// ready, folds the board up on a tuck and hides it, keeps everything for the
/// grace period and then lets go of it all; a lost device is a cold reveal.
/// The board tells it of reveals and tucks, and hears back when the board is
/// shown, hidden, drawn or let go of. UI thread only.
/// </summary>
sealed class BoardLifecycle
{
    readonly BoardContext _board;
    readonly BoardPaint _paint;
    readonly RowScroller _scroller;
    readonly IUiTimer _grace;
    readonly BoardLife _life = new();
    FirstFade? _art;

    public BoardLifecycle(BoardContext board, BoardPaint paint, RowScroller scroller, BoardOptions options)
    {
        (_board, _paint, _scroller) = (board, paint, scroller);
        _grace = board.Ui.CreateTimer(options.Grace ?? BoardLife.Grace, () => Do(_life.GraceOver()));
    }

    /// <summary>The frame was made and laid out: the board is about to show.</summary>
    public event Action? Shown;

    /// <summary>The devices are ready and the prints drawn.</summary>
    public event Action? Drawn;

    /// <summary>The board has folded up and its window hidden.</summary>
    public event Action? Hidden;

    /// <summary>The frame is about to be let go of.</summary>
    public event Action? Releasing;

    /// <summary>A new frame was made, its window still hidden.</summary>
    public event Action<BoardFrame>? Made;

    /// <summary>A measurement of the devices, for development tools.</summary>
    public event Action<string>? Measured;

    public LifeState State => _life.State;

    /// <summary>The board is on screen (shown or folding).</summary>
    public bool OnScreen => _life.OnScreen;

    /// <summary>Where the board comes down.</summary>
    public BoardPlace? Place { get; set; }

    /// <summary>Lays the row and the frame out for the place.</summary>
    public Action<BoardFrame, bool> Lay { get; set; } = (_, _) => { };

    /// <summary>The board comes down, taking the pointer on the way from the edge too if the place has one.</summary>
    public void Reveal()
    {
        if (_paint.Graphics is { Lost: true })
        {
            Do(_life.DeviceLost());
        }
        Do(_life.Reveal());
        // Brought down again while it folds, the window is not shown anew: the way is given here as well.
        _board.Frame?.Input.Way(Place?.Approach);
    }

    public void Tuck() => Do(_life.Tuck());

    public void EndGrace() => Do(_life.GraceOver());

    public void LoseDevice() => Do(_life.DeviceLost());

    public void Dispose()
    {
        _grace.Stop();
        ReleaseAll();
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
        if (_board.Frame is not { } frame)
        {
            return;
        }
        frame.Kit.Revealed = _board.Revealed;
        frame.Kit.Reduced = _board.Reduced;
        if (effects.HasFlag(LifeEffects.Show) && Place is { } place)
        {
            Lay(frame, false);
            frame.Views.Wake(_board.Row, PrintViews.AheadShare, _paint.Theme(), _paint.Painting());
            frame.Show(place, _board.Way);
            Shown?.Invoke();
        }
        if (effects.HasFlag(LifeEffects.Place))
        {
            frame.Hinge.Down();
        }
        if (effects.HasFlag(LifeEffects.Open))
        {
            frame.Hinge.Open(_board.Clock, _board.Way);
        }
        if (effects.HasFlag(LifeEffects.DrawPrints))
        {
            Draw(frame);
        }
        if (effects.HasFlag(LifeEffects.Fold))
        {
            frame.Hinge.Close(_board.Clock, _board.Way, () => Do(_life.Folded()));
        }
        if (effects.HasFlag(LifeEffects.Hide))
        {
            frame.Hide();
            Hidden?.Invoke();
            _scroller.Rest();
            frame.Views.Rest(_board.Row, _board.Held());
            _art?.Settle();
            Collect();
        }
        if (effects.HasFlag(LifeEffects.StartGrace))
        {
            _grace.Start();
        }
    }

    /// <summary>
    /// Hidden and kept warm: what the reveal's motions left behind is collected
    /// now, not at the end of the grace period. Every motion makes animations
    /// whose wrappers hold the compositor's native objects until they are
    /// collected, and nothing else would collect them while Tack sleeps, so a
    /// board revealed every minute or two never gave them back: measured,
    /// 39 MB warm after one reveal, 52 MB after twenty and 65 MB after forty,
    /// and a steady 38 MB with this. The heap is a few MB, and the board is
    /// already out of sight.
    /// </summary>
    static void Collect()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }

    void MakeFrame()
    {
        var place = Place ??= BoardPlace.UnderPointer();
        _paint.Place = place;
        var frame = BoardFrame.Make(place, _board.Clock, _board.Input.Window);
        _board.Frame = frame;
        _art = new FirstFade(frame.Kit, [.. frame.Scene.Chrome.ArtLayers, frame.Buttons.Broom.Art, frame.Buttons.Update.Art]);
        _art.Undrawn();
        _board.Input.Attach(frame);
        Made?.Invoke(frame);
        frame.Paint(_paint.Theme(), _paint.Look.Frame);
        _board.Row.Layout(place.LogicalWidth);
        _scroller.Attach(frame);
        _scroller.Rest();
    }

    void StartDevices()
    {
        var order = DeviceOrder.For(_board.Row, _board.Frame, _paint.Theme(), Place ?? BoardPlace.UnderPointer());
        DeviceWorker.Start(_life.Generation, order, _board.Ui, DevicesDone);
    }

    void DevicesDone(int generation, DeviceKit? kit, Exception? failure)
    {
        if (kit is null)
        {
            if (generation == _life.Generation && _board.Frame is { } bare)
            {
                bare.Kit.Undrawable = true;
                _paint.Paint(bare, _life.OnScreen);
            }
            Do(_life.DevicesFailed(generation));
            return;
        }
        var effects = _life.DevicesReady(generation);
        if (effects.HasFlag(LifeEffects.DropDevices) || _board.Frame is not { } frame)
        {
            kit.Dispose();
            return;
        }
        _paint.Graphics = new BoardGraphics(frame.Compositor, kit);
        Measured?.Invoke($"devices worker_ms={kit.Ms.Devices:F1} decode_ms={kit.Ms.Decode:F1}");
        Do(effects);
    }

    /// <summary>The devices are ready: the wool, the grain, and every print near the view drawn.</summary>
    void Draw(BoardFrame frame)
    {
        if (_paint.Graphics is not { } graphics)
        {
            return;
        }
        try
        {
            frame.Scene.Chrome.SetArt(graphics.Art);
            _paint.Paint(frame, _life.OnScreen);
            Drawn?.Invoke();
            _art?.Drawn();
            graphics.Settle();
        }
        catch (COMException e) when (DeviceLoss.Is(e))
        {
            DevTrace.Write($"board: the device was lost while drawing: {e.Message}");
            Do(_life.DeviceLost());
        }
    }

    void ReleaseAll()
    {
        Releasing?.Invoke();
        _board.Input.Detach();
        _scroller.Attach(null);
        _board.Frame?.Keyframer.CancelAll();
        PrintViews.Forget(_board.Row.Items);
        _paint.Graphics?.Dispose();
        _paint.Graphics = null;
        _board.Frame?.Dispose();
        _board.Frame = null;
        _art = null;
        // The compositor's wrappers hold native objects until they are collected; an idle board would keep them for long.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        // Aggressive: the heap the board's motions grew is handed back to Windows, not kept for later.
        GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }
}
