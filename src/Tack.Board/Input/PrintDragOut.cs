using Tack.Board.Devices;
using Tack.Board.Prints;
using Tack.Core.Diagnostics;
using Tack.Core.Threading;
using Tack.Services.Pinboard;

namespace Tack.Board.Input;

/// <summary>
/// Dragging a print out of the board to another app, as the XAML board's
/// print drag, with OLE's drag loop: started from the press that moved past
/// the drag distance, once the app has the print's file (it may still be
/// writing a capture, and marks the drag so the board never tucks under it).
/// It carries the print's file or folder as Explorer would, so it can be
/// dropped wherever Windows takes a file, and a note's text too; the file's
/// picture follows the pointer (<see cref="DragOutData"/>). The app hears
/// when it is over, and unpins the print if the drop moved its file away. UI thread only.
/// </summary>
sealed class PrintDragOut(BoardSight sight, IBoardActions actions, IUiQueue ui)
{
    /// <summary>A drag out is asked for or under way: its loop holds the pointer.</summary>
    public bool Active { get; private set; }

    /// <summary>The drag is over (or never started), after the app heard so.</summary>
    public event Action? Ended;

    /// <summary>Asks the app for <paramref name="item"/>'s file, then drags it out, held at <paramref name="grab"/> in its slot (logical px); returns at once.</summary>
    public void Start(PrintItem item, (double X, double Y) grab)
    {
        Active = true;
        Task<string?> asked;
        try
        {
            asked = actions.DragOutAsync(item.Id);
        }
        catch (Exception e)
        {
            DevTrace.Write($"drag: {item.Id} cannot be dragged out: {e.Message}");
            End(item, null);
            return;
        }
        // The drag loop runs on the UI thread, with the button still held: it starts as soon as the file is known.
        asked.ContinueWith(task => ui.Post(() => Drag(item, grab, task)), TaskScheduler.Default);
    }

    void Drag(PrintItem item, (double X, double Y) grab, Task<string?> asked)
    {
        var path = asked.IsCompletedSuccessfully ? asked.Result : null;
        if (path is null || sight.Frame is not { } frame)
        {
            End(item, path);
            return;
        }
        // The drag loop runs no dispatcher work, so the compositor commits nothing while it runs:
        // the peel the app just asked for is committed first.
        frame.Compositor.RequestCommitAsync().Completed = (_, _) => ui.Post(() => Loop(item, path, frame, grab));
    }

    void Loop(PrintItem item, string path, BoardFrame frame, (double X, double Y) grab)
    {
        try
        {
            using var card = Card(item);
            // XAML held the card where it was grabbed, in the screen's pixels.
            var scale = sight.Painting()?.Scale ?? 1;
            var held = ((int)Math.Round(grab.X * scale), (int)Math.Round(grab.Y * scale));
            var effect = DragOutData.Drag(frame.Input.Handle, path, item.Print, sight.Painting()?.Devices, card, held);
            DevTrace.Write($"drag: {item.Id} dropped with effect {effect}");
        }
        catch (Exception e)
        {
            DevTrace.Write($"drag: {item.Id} did not start: {e.Message}");
        }
        finally
        {
            End(item, path);
        }
    }

    void End(PrintItem item, string? path)
    {
        Active = false;
        actions.DragOutEnded(item.Id, path);
        Ended?.Invoke();
    }

    /// <summary>A note has no picture of its own: the card itself follows the pointer, as XAML drew it, at the screen's pixels.</summary>
    Decoded? Card(PrintItem item)
    {
        if (!item.Print.IsNote || sight.Painting() is not { } painting)
        {
            return null;
        }
        var pixels = (Math.Max(1, (int)Math.Ceiling(item.W * painting.Scale)), Math.Max(1, (int)Math.Ceiling(item.H * painting.Scale)));
        try
        {
            return FaceArt.Draw(item.Print, painting, item.W, item.H, pixels);
        }
        catch (Exception e)
        {
            DevTrace.Write($"drag: no card for the drag: {e.Message}");
            return null;
        }
    }
}
