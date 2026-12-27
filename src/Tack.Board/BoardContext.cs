using Tack.Board.Input;
using Tack.Board.Motion;
using Tack.Board.Prints;
using Tack.Board.Row;
using Tack.Board.Theme;
using Tack.Core.Pinboard.Motion;
using Tack.Core.Settings;
using Tack.Core.Threading;
using Tack.Services.Pinboard;

namespace Tack.Board;

/// <summary>
/// What the board's motion and feedback parts share: the row, the app's
/// actions, the look, the clock, the timers, the frame while it is made,
/// whether the board is down, and what it draws with. Made once by the board.
/// UI thread only.
/// </summary>
sealed class BoardContext(IUiQueue ui, IBoardActions actions, PrintRow row, MotionClock clock, BoardInput input)
{
    public IUiQueue Ui { get; } = ui;

    public IBoardActions Actions { get; } = actions;

    public Action? OpenUpdates { get; set; }

    public PrintRow Row { get; } = row;

    /// <summary>The Speed setting's scale, for every duration on the board.</summary>
    public MotionClock Clock { get; } = clock;

    /// <summary>The pointer, drops and drags out: hover follows the row as it changes.</summary>
    public BoardInput Input { get; } = input;

    /// <summary>Choreography timers, all cancelled on tuck.</summary>
    public BoardTimers Timers { get; } = new(ui);

    /// <summary>For tilts, leans and the breeze.</summary>
    public Random Random { get; } = Random.Shared;

    /// <summary>The settings the board follows, as last heard.</summary>
    public BoardLook Look { get; set; } = BoardLook.Of(new TackSettings());

    /// <summary>The board's frame while it is made, else null.</summary>
    public BoardFrame? Frame { get; set; }

    /// <summary>Down, or coming down, as the app said. Cleared the moment a tuck starts.</summary>
    public bool Revealed { get; set; }

    /// <summary>Windows asks for less motion (or the harness does): plain fades and slides instead of swings.</summary>
    public Func<bool> ReducedNow { get; set; } = () => false;

    public bool Reduced => ReducedNow();

    /// <summary>How the board comes down and goes up now: less motion slides it plainly, else the Slide setting says.</summary>
    public RevealWay Way => Reduced ? RevealWay.Reduced : Look.Slide ? RevealWay.Slide : RevealWay.Swing;

    /// <summary>The board's colours.</summary>
    public Func<BoardTheme> Theme { get; set; } = () => throw new InvalidOperationException("no theme yet");

    /// <summary>What drawing takes now; null until the devices are ready.</summary>
    public Func<Painting?> Painting { get; set; } = () => null;

    /// <summary>The keyframer of the frame, while it is made.</summary>
    public Keyframer? Keyframer => Frame?.Keyframer;

    /// <summary>The print that keeps its visuals wherever the row is, tucked or not: the keyboard's.</summary>
    public Func<PrintItem?> Held { get; set; } = () => null;

    /// <summary><paramref name="item"/>'s visuals, made now if it has none; null without a frame.</summary>
    public PrintVisual? Wake(PrintItem item) => Frame?.Views.WakeOne(item, Theme(), Painting());
}
