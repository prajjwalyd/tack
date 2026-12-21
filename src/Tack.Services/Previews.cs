using Tack.Core.Diagnostics;
using Tack.Core.Reveal;
using Tack.Core.Threading;
using Tack.Services.Pinboard;
using Tack.Windows.Display;

namespace Tack.Services;

/// <summary>
/// A motion setting changed in Settings shows on the live board, so the person
/// sees what they chose (<see cref="MotionPreviews"/>). The board comes down on
/// the monitor Settings is on as a new print's does, never taking the keyboard,
/// and peeks for the motion and a moment more; then the usual rules tuck it, so
/// a pointer that comes onto it keeps it down. Already down (Settings holds it
/// while it has the focus), it moves there if it was elsewhere and stays as its
/// rules keep it. Either way the board then plays the preview itself. A change
/// plays afresh over the one before. Nothing plays with Windows' animation
/// effects off, or with something full screen there. UI thread.
/// </summary>
public sealed class Previews(AppState state, Reveal reveal, IBoardHost board, BoardFeed feed, IUiQueue ui)
{
    /// <summary>The Slide setting was changed in Settings, whose window is <paramref name="settings"/> (0 if not known).</summary>
    public void Slide(nint settings) => Play(MotionPreviews.ForSlide(board.Reduced), settings);

    /// <summary>The flight was turned on or off in Settings, whose window is <paramref name="settings"/> (0 if not known).</summary>
    public void Flight(bool on, nint settings) => Play(MotionPreviews.ForFlight(on, board.Reduced), settings);

    void Play(MotionPreview preview, nint settings)
    {
        if (preview == MotionPreview.None)
        {
            return;
        }
        var place = settings != 0 ? Placement.Over(settings, state.BoardScale) : Placement.UnderPointer(state.BoardScale);
        if (Monitors.FullScreenAt(place.Position.X + place.Size.W / 2, place.Position.Y + place.Size.H / 2))
        {
            DevTrace.Write("preview: something is full screen there, so the board stays up");
            return;
        }
        TimeSpan peek;
        lock (state.Gate)
        {
            peek = MotionPreviews.Peek(preview, state.Settings.Reveal);
        }
        var wasDown = !reveal.Show(RevealReason.New, place, peek);
        DevTrace.Write($"preview: {preview}, the board {(wasDown ? "down already" : "brought down for it")}");
        // Posted after the reveal's own post, which tells the board it is down: the board hears of the preview after that.
        ui.Post(() => feed.RaisePreview(preview, wasDown));
    }
}
