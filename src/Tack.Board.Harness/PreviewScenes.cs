using Tack.Core.Pinboard.Life;
using Tack.Core.Reveal;
using Tack.Core.Threading;
using Tack.Services.Pinboard;

namespace Tack.Board.Harness;

/// <summary>
/// Films of the previews a change in Settings plays, the fake app doing what
/// the app's <see cref="Services.Previews"/> does: the look changes first, the
/// board comes down as for a new print if it is up, the board hears of the
/// preview, and a board brought down for it tucks once the peek and the leave
/// delay are over, as the app's watch tucks it. The Slide setting turned on
/// (the board slides down, holds and slides up) and off (it swings down and
/// folds up), and the flight turned on (it comes down and the newest print
/// flies in again from the middle of the screen, or a blank card on an empty
/// board) are filmed from a tucked board; the Slide setting changed while the
/// board is down, as Settings holds it, from a board brought down first (it
/// goes up and comes down the new way). The board must have been revealed once. UI thread only.
/// </summary>
sealed class PreviewScenes(CompositionBoard board, FakeActions app, HarnessScenes scenes, Curtain curtain, IUiQueue ui, BoardLook look)
{
    /// <summary>A board brought down for the replay's film settles this long before it starts.</summary>
    const int Settle = 1500;

    BoardLook _look = look;

    bool Down => board.State is LifeState.FrameFirst or LifeState.Shown;

    public void Film(HarnessWindow.Command command)
    {
        switch (command)
        {
            case HarnessWindow.Command.FilmPreviewSlide or HarnessWindow.Command.FilmPreviewSwing:
                var slide = command == HarnessWindow.Command.FilmPreviewSlide;
                Harness.Film.Take(board, curtain, ui, slide ? "preview-slide" : "preview-swing", 2400, () => Play(MotionPreview.Reveal, _look with { Slide = slide }));
                break;
            case HarnessWindow.Command.FilmPreviewFlight:
                Harness.Film.Take(board, curtain, ui, "preview-flight", 2800, () => Play(MotionPreview.Flight, _look with { Flight = true }));
                break;
            case HarnessWindow.Command.FilmPreviewReplay when !Down:
                scenes.Reveal(RevealReason.Tray);
                Stills.After(ui, Settle, "replay's board settled", () => Film(command));
                break;
            case HarnessWindow.Command.FilmPreviewReplay:
                Harness.Film.Take(board, curtain, ui, "preview-replay", 1400, () => Play(MotionPreview.Reveal, _look with { Slide = !_look.Slide }));
                break;
        }
    }

    void Play(MotionPreview preview, BoardLook changed)
    {
        _look = changed;
        app.Feed.RaiseLookChanged(changed);
        var wasDown = Down;
        // Posted, as the app posts its reveal: the board has the new look before it comes down.
        ui.Post(() =>
        {
            if (!wasDown)
            {
                scenes.Reveal(RevealReason.New);
                var peek = MotionPreviews.Peek(preview, changed.Speed) + changed.Speed.LeaveDelay();
                Stills.After(ui, (int)peek.TotalMilliseconds, "the peek is over", scenes.Tuck);
            }
            app.Feed.RaisePreview(preview, wasDown);
        });
    }
}
