using Tack.Board.Prints;
using Tack.Core.Diagnostics;
using Tack.Core.Pinboard.Input;
using Tack.Services.Pinboard;

namespace Tack.Board.Input;

/// <summary>
/// Hands what finished gestures ask for to the app, as the XAML board's
/// pointer outcomes: copy, open, edit, drag out (<see cref="PrintDragOut"/>),
/// the menu at the pointer. A print gone is only still copied: that click was
/// made. UI thread only.
/// </summary>
sealed class GestureOutcomes(BoardSight sight, IBoardActions actions, PrintDragOut drag)
{
    /// <summary>Does what <paramref name="outcomes"/> ask, the pointer at <paramref name="pointer"/> (logical px on the window), where a drag out is held.</summary>
    public void Run(IReadOnlyList<GestureOutcome> outcomes, (double X, double Y)? pointer)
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
                    drag.Start(item, pointer is { } at ? sight.InSlot(item, at.X, at.Y) : (item.W / 2, item.H / 2));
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
