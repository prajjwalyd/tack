using Tack.Core.Threading;

namespace Tack.Board.Motion;

/// <summary>
/// The Slide setting's preview on a board that was down already: it folds up
/// (or slides up) the way it now goes, waits a beat out of sight and comes down
/// again that way, as a tuck and a reveal would, while its window stays where it
/// is and the app still has it down. Each one starts from wherever the last left
/// the board, so quick changes turn it straight round. The breeze rests until it
/// is down again, and every kept pin glints as it comes back into the light. A
/// tuck ends it: its timers go with the board's, and the tuck's fold takes over
/// the hinge. UI thread only.
/// </summary>
sealed class RevealReplay(BoardContext board, PrintMotions motions, Gusts gusts)
{
    /// <summary>Folded up, before it comes down again: long enough to read as gone. Class A.</summary>
    const double PauseMs = 250;

    IUiTimer? _down;
    IUiTimer? _breeze;

    public void Play()
    {
        if (board.Frame is not { } frame)
        {
            return;
        }
        board.Timers.Cancel(_down);
        board.Timers.Cancel(_breeze);
        gusts.Stop();
        frame.Hinge.Close(board.Clock, board.Way, () => _down = board.Timers.Later(board.Clock.Scaled(PauseMs), Down));
    }

    void Down()
    {
        if (board.Frame is not { } frame || !board.Revealed)
        {
            return;
        }
        frame.Hinge.Open(board.Clock, board.Way);
        motions.GlintAll();
        _breeze = board.Timers.Later(board.Clock.RestMs(board.Reduced), gusts.Start);
    }
}
