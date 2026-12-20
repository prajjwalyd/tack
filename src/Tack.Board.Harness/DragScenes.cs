using Tack.Board.Hosting;
using Tack.Core.Reveal;
using Tack.Core.Threading;
using Windows.Win32;
using Windows.Win32.Foundation;
using static Tack.Board.Harness.PostedPointer;

namespace Tack.Board.Harness;

/// <summary>
/// Stills of a print carried along the row, the drag scripted on the board's
/// own input window (<see cref="PostedPointer"/>), always the third print (the
/// second of the unkept ones): carried two places right and let go (the lift,
/// the others gliding aside, the drop); carried to the board's right side and
/// held there (the row scrolling on); given up with Esc, or by a tuck (the
/// row going back); and pulled down off the board, which starts the drag out
/// (logged, never handed to OLE: <see cref="FakeActions.DryDragOut"/>). The
/// first still shows the board before the press. UI thread only.
/// </summary>
sealed class DragScenes(CompositionBoard board, FakeActions app, HarnessScenes scenes, Curtain curtain, IUiQueue ui)
{
    /// <summary>When the press comes after the stills are asked for.</summary>
    const int Lead = 1000;

    const int Carried = 2;

    public void Along() => Script("drag", [150, Lead + 100, Lead + 300, Lead + 500, Lead + 650, Lead + 950, Lead + 1100, Lead + 1500], (x, y) =>
        [new(0, Act.Down, x, y), .. Path(0, 600, x, y, PastNext(2, x), y), new(900, Act.Up, PastNext(2, x), y)]);

    public void Edge() => Script("drag-edge", [150, Lead + 300, Lead + 600, Lead + 1000, Lead + 1600, Lead + 2200, Lead + 3000, Lead + 3500], (x, y) =>
        [new(0, Act.Down, x, y), .. Path(0, 500, x, y, NearRight(), y), new(3100, Act.Up, NearRight(), y)]);

    public void Escape() => Script("drag-cancel", [150, Lead + 300, Lead + 600, Lead + 750, Lead + 900, Lead + 1100, Lead + 1500], (x, y) =>
        [new(0, Act.Down, x, y), .. Path(0, 500, x, y, PastNext(2, x), y), new(700, Act.Escape), new(900, Act.Up, PastNext(2, x), y)]);

    public void Out() => Script("drag-out", [150, Lead + 150, Lead + 300, Lead + 450, Lead + 600, Lead + 900], (x, y) =>
        [new(0, Act.Down, x, y), .. Path(0, 200, x, y, x + 60, y), .. Path(200, 300, x + 60, y, x + 60, y + 220), new(800, Act.Up, x + 60, y + 220)]);

    /// <summary>Carried, then the board tucks; it comes down again a second later, its row as it was.</summary>
    public void Tuck()
    {
        Script("drag-tuck", [150, Lead + 300, Lead + 2800], (x, y) =>
            [new(0, Act.Down, x, y), .. Path(0, 500, x, y, PastNext(2, x), y), new(800, Act.Up, PastNext(2, x), y)]);
        Stills.After(ui, Lead + 650, "tuck mid-carry", scenes.Tuck);
        Stills.After(ui, Lead + 1800, "reveal again", () => scenes.Reveal(RevealReason.Tray));
    }

    /// <summary>
    /// Stills at <paramref name="stillsMs"/> from now, named <paramref name="name"/>,
    /// of the drag <paramref name="script"/> makes from the carried print's
    /// middle, posted from <see cref="Lead"/> on.
    /// </summary>
    void Script(string name, int[] stillsMs, Func<int, int, Step[]> script)
    {
        if (board.PrintPoint(Carried) is not { } at)
        {
            HarnessLog.Write($"{name}: no print {Carried} to carry");
            return;
        }
        var steps = script(at.X, at.Y);
        Stills.Take(board, curtain, ui, name, stillsMs);
        Stills.After(ui, Lead, name, () =>
        {
            app.DryDragOut = true;
            Play(board.KeyboardWindow, steps, () => ui.Post(() => app.DryDragOut = false));
        });
    }

    /// <summary>A little past the middle of the print <paramref name="places"/> along from the carried one, from <paramref name="x"/> if there is none.</summary>
    int PastNext(int places, int x) => board.PrintPoint(Carried + places) is { } next ? next.X + 10 : x + 300;

    /// <summary>Just inside the board's right side, where the row scrolls on: physical px on the input window.</summary>
    int NearRight()
    {
        if (board.BoardOnScreen is not { } area || !PInvoke.GetWindowRect((HWND)board.KeyboardWindow, out var window))
        {
            return 0;
        }
        var scale = BoardPlace.At(area.X, area.Y).Scale;
        // The board's rect takes its lift margin either side; the row scrolls within 48 px of its side.
        return area.X + area.W - window.left - (int)Math.Round(32 * scale);
    }
}
