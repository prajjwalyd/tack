using Tack.Board.Hosting;
using Tack.Core.Geometry;
using Tack.Core.Reveal;
using Tack.Core.Threading;

namespace Tack.Board.Harness;

/// <summary>
/// The board brought down and sent up again and again, as a hand at the
/// screen's edge does it in a hurry: a tuck mid-swing, a reveal mid-fold, a
/// reveal just after the fold is over and the window hidden, and a reveal
/// long after. <see cref="RevealProbe"/> reads how far down the board reaches
/// all along, over the curtain, so a jump shows in the log. The board must be
/// down when it starts; it is left down.
/// </summary>
static class RevealStress
{
    /// <summary>Each step: how long after the one before, ms, and whether it reveals or tucks.</summary>
    static readonly (int AfterMs, bool Reveal)[] Steps =
    [
        (0, false), (500, true), (140, false), (90, true), (700, false), (60, true),
        (700, false), (260, true), (700, false), (330, true), (120, false), (420, true),
        (700, false), (1200, true),
    ];

    /// <summary>After the last step, until the probe stops: the last swing has settled.</summary>
    const int TailMs = 1200;

    public static void Run(CompositionBoard board, Curtain curtain, IUiQueue ui, HarnessScenes scenes, RevealReason reason)
    {
        if (board.BoardOnScreen is not { } area || board.Window == 0)
        {
            HarnessLog.Write("stress: the board is not down");
            return;
        }
        var place = BoardPlace.At(area.X, area.Y);
        var scale = place.Scale;
        var cover = new Rect(area.X, area.Y, area.W, area.H + (int)(60 * scale));
        curtain.Cover(cover, board.Window);
        var column = new Rect(area.X + area.W / 2, area.Y, 1, cover.H);
        var total = Steps.Sum(step => step.AfterMs) + TailMs;
        RevealProbe.Run(column, total, () => ui.Post(curtain.Lift));
        var thread = new Thread(() =>
        {
            foreach (var (afterMs, reveal) in Steps)
            {
                Thread.Sleep(afterMs);
                ui.Post(() =>
                {
                    HarnessLog.Write($"stress: {(reveal ? "reveal" : "tuck")} from {board.State}");
                    if (reveal)
                    {
                        scenes.Reveal(reason, place);
                    }
                    else
                    {
                        scenes.Tuck();
                    }
                });
            }
        }) { IsBackground = true, Name = "stress" };
        thread.Start();
    }
}
