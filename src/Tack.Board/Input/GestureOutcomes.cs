using Tack.Board.Prints;
using Tack.Core.Diagnostics;
using Tack.Core.Pinboard.Input;
using Tack.Services.Pinboard;

namespace Tack.Board.Input;

/// <summary>
/// Hands what finished gestures ask for to the app, as the XAML board's
/// pointer outcomes: copy, open, edit, a drag along the row or out
/// (<see cref="PrintDrags"/>), the menu at the pointer. A print gone is only
/// still copied: that click was made. UI thread only.
/// </summary>
sealed class GestureOutcomes(BoardSight sight, IBoardActions actions, PrintDrags drags)
{
    /// <summary>
    /// Does what <paramref name="outcomes"/> ask, the press made at
    /// <paramref name="pressed"/> and the pointer now at <paramref name="pointer"/>
    /// (logical px on the window), which way a drag goes and where it is held.
    /// </summary>
    public void Run(IReadOnlyList<GestureOutcome> outcomes, (double X, double Y) pressed, (double X, double Y)? pointer)
    {
        foreach (var (action, id) in outcomes)
        {
            if (action == GestureAction.Copy)
            {
                _ = Copy(id);
                continue;
            }
            if (sight.Find(id) is not { } item)
            {
                continue;
            }
            switch (action)
            {
                case GestureAction.Open:
                    actions.Open(id);
                    break;
                case GestureAction.Edit:
                    actions.Edit(id);
                    break;
                case GestureAction.StartDrag:
                    drags.Start(item, pressed, pointer ?? pressed);
                    break;
                case GestureAction.Menu:
                    actions.ShowMenu(id, null);
                    break;
            }
        }
    }

    async Task Copy(string id)
    {
        try
        {
            await actions.CopyAsync(id);
        }
        catch (Exception e)
        {
            DevTrace.Write($"board: copying {id} failed: {e.Message}");
        }
    }
}
