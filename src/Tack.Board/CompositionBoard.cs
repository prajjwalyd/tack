using System.Runtime.InteropServices;
using Tack.Board.Devices;
using Tack.Board.Drawing;
using Tack.Board.Hosting;
using Tack.Board.Row;
using Tack.Board.Theme;
using Tack.Core.Diagnostics;
using Tack.Core.Geometry;
using Tack.Core.Pinboard.Life;
using Tack.Core.Pinboard.Motion;
using Tack.Core.Prints;
using Tack.Core.Threading;

namespace Tack.Board;

/// <summary>
/// The board drawn with the OS's compositor, no XAML: it costs nothing until
/// it is revealed, comes down frame first while a worker makes its devices,
/// draws its prints when they are ready, folds up on a tuck, stays warm for
/// the grace period and then lets go of everything (<see cref="BoardLife"/>
/// decides; this class does what it says). So far it shows the row at rest:
/// pointer input, scrolling, flights and feedback come later. UI thread only.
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
    BoardTheme? _theme;
    BoardAppearance _look = BoardAppearance.Default;
    BoardPlace? _place;
    BoardFrame? _frame;
    BoardGraphics? _graphics;

    public CompositionBoard(IUiQueue ui, BoardOptions? options = null)
    {
        (_ui, _options) = (ui, options ?? new BoardOptions());
        _grace = ui.CreateTimer(_options.Grace ?? BoardLife.Grace, () => Do(_life.GraceOver()));
        _timer.Measured += line => Measured?.Invoke(line);
    }

    /// <summary>A measurement of a reveal ("commit kind=cold ms=12.3"), for development tools.</summary>
    public event Action<string>? Measured;

    /// <summary>The pointer left the board's window region.</summary>
    public event Action? PointerLeft;

    public LifeState State => _life.State;

    /// <summary>The board's window while it is made, else 0.</summary>
    public nint Window => _frame?.Window.Handle ?? 0;

    /// <summary>The board on screen while its window shows, physical px.</summary>
    public Rect? BoardOnScreen => _life.OnScreen ? _frame?.BoardOnScreen : null;

    bool Reduced => _options.Reduced ?? !(_theme?.AnimationsEnabled ?? true);

    /// <summary>The app's prints, in row order.</summary>
    public void SetPrints(IReadOnlyList<Print> prints)
    {
        foreach (var gone in _row.Set(prints))
        {
            _frame?.Views.Drop(gone);
        }
        if (_frame is { } frame && _place is { } place)
        {
            _row.Layout(place.LogicalWidth);
            frame.Layout(_row, place);
            Paint();
        }
    }

    public void SetAppearance(BoardAppearance look)
    {
        var frameChanged = look.Frame != _look.Frame;
        _look = look;
        _clock.SetScale(look.MotionScale);
        if (_theme is { } theme && !theme.Follow(look.Felt, look.Paper) && frameChanged)
        {
            _frame?.Paint(theme, look.Frame);
        }
    }

    /// <summary>The board comes down at <paramref name="place"/>.</summary>
    public void Reveal(BoardPlace place)
    {
        _place = place;
        if (_graphics is { Lost: true })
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
    public void Tuck() => Do(_life.Tuck());

    /// <summary>Ends the grace period now, as if it had run out (development tools, and memory pressure later).</summary>
    public void EndGrace() => Do(_life.GraceOver());

    /// <summary>Acts as if the GPU device were lost, to try the recovery (development tools).</summary>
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
        if (_frame is not { } frame)
        {
            return;
        }
        if (effects.HasFlag(LifeEffects.Show) && _place is { } place)
        {
            _row.Layout(place.LogicalWidth);
            frame.Layout(_row, place);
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
            frame.Views.Rest(_row);
        }
        if (effects.HasFlag(LifeEffects.StartGrace))
        {
            _grace.Start();
        }
    }

    BoardTheme Theme()
    {
        if (_theme is null)
        {
            _theme = new BoardTheme(_ui, _options.Theme);
            _theme.Follow(_look.Felt, _look.Paper);
            _theme.Changed += Paint;
        }
        return _theme;
    }

    void MakeFrame()
    {
        var place = _place ?? BoardPlace.UnderPointer();
        _place = place;
        var frame = BoardFrame.Make(place, _clock);
        _frame = frame;
        frame.Window.PointerLeft += () => PointerLeft?.Invoke();
        frame.Paint(Theme(), _look.Frame);
    }

    void StartDevices()
    {
        var theme = Theme();
        var scale = (_place ?? BoardPlace.UnderPointer()).Scale;
        _row.Layout((_place ?? BoardPlace.UnderPointer()).LogicalWidth);
        var order = new WorkOrder([.. ArtFiles(theme, scale).Select(ArtLibrary.PathOf)], PrintViews.Requests(_row, PrintViews.AheadShare, scale));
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
        _graphics = new BoardGraphics(frame.Compositor, kit);
        Measured?.Invoke($"devices worker_ms={kit.Ms.Devices:F1} decode_ms={kit.Ms.Decode:F1}");
        Do(effects);
    }

    /// <summary>The devices are ready: the wool, the grain, and every print near the view drawn.</summary>
    void Draw()
    {
        if (_frame is not { } frame || _graphics is not { } graphics)
        {
            return;
        }
        try
        {
            frame.Scene.Chrome.SetArt(graphics.Art);
            Paint();
            graphics.ReleaseLeftovers();
            _timer.Commit(frame.Compositor, "prints");
        }
        catch (COMException e) when (DeviceLoss.Is(e))
        {
            DevTrace.Write($"board: the device was lost while drawing: {e.Message}");
            Do(_life.DeviceLost());
        }
    }

    /// <summary>Paints the frame and every print with visuals in the current theme and look: drawn if the devices are ready, else blank.</summary>
    void Paint()
    {
        if (_frame is not { } frame)
        {
            return;
        }
        var theme = Theme();
        frame.Paint(theme, _look.Frame);
        var painting = Painting();
        frame.Views.PaintAll(_row, theme, painting);
        frame.Views.Wake(_row, _life.OnScreen ? PrintViews.AheadShare : 0, theme, painting);
    }

    Prints.Painting? Painting() =>
        _graphics is { } graphics && _place is { } place ? graphics.Painting(Theme(), place.Scale) : null;

    void ReleaseAll()
    {
        PrintViews.Forget(_row);
        _graphics?.Dispose();
        _graphics = null;
        _frame?.Dispose();
        _frame = null;
        // The compositor's wrappers hold native objects until they are collected; an idle board would keep them for long.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    /// <summary>The art the board shows, for the worker to decode ahead: the wool, the grain, the fibre, the pins and the shadows.</summary>
    IEnumerable<string> ArtFiles(BoardTheme theme, double scale)
    {
        var baked = ArtLibrary.ScaleFor(scale);
        IEnumerable<string> pins = [.. Enum.GetValues<Core.Pinboard.PinColor>().Select(BoardTheme.PinName), "pin-shadow", "brass", "rest", "note"];
        return [.. _frame?.Scene.Chrome.ArtFiles ?? [], ArtLibrary.Fibre, .. pins.Select(name => ArtLibrary.Baked(theme.Themed(name), baked))];
    }
}
