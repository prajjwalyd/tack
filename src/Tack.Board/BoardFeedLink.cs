using Tack.Core.Diagnostics;
using Tack.Services.Pinboard;

namespace Tack.Board;

/// <summary>
/// Every event of the app's <see cref="BoardFeed"/> the XAML board's
/// controller hears, handed to the composition board: prints added, gone,
/// changed, reordered and copied, a drag out starting and ending, the reveal
/// and the tuck, a preview of a motion setting, a notice and the look. The feed raises
/// them on the UI thread, in order. One that fails is traced, as the XAML
/// board's parts are, and the board carries on.
/// </summary>
static class BoardFeedLink
{
    public static void Listen(BoardFeed feed, CompositionBoard board)
    {
        feed.PrintAdded += (print, animate, flight) => Safe("added", () => board.Changes.Added(print, animate, flight));
        feed.PrintRemoved += (id, how) => Safe("removed", () => board.Changes.Removed(id, how));
        feed.PrintUpdated += print => Safe("updated", () => board.Changes.Updated(print));
        feed.OrderChanged += ids => Safe("order", () => board.Changes.Reordered(ids));
        feed.PrintCopied += id => Safe("copied", () => board.Changes.Copied(id));
        feed.PrintDragging += id => Safe("dragging", () => board.DragStarted(id));
        feed.PrintDragEnded += id => Safe("drag ended", () => board.DragEnded(id));
        feed.Revealed += (reason, scale) => Safe("revealed", () => board.Revealed(reason, scale));
        feed.Tucking += () => Safe("tucking", board.Tuck);
        feed.Preview += (preview, wasDown) => Safe("preview", () => board.Preview(preview, wasDown));
        feed.Notice += text => Safe("notice", () => board.ShowNotice(text));
        feed.Cleared += (prints, undo, dismiss) => Safe("cleared", () => board.Cleared(prints, undo, dismiss));
        feed.LookChanged += look => Safe("look", () => board.SetLook(look));
    }

    static void Safe(string what, Action handle)
    {
        try
        {
            handle();
        }
        catch (Exception e)
        {
            DevTrace.Write($"board: the feed's {what} failed: {e}");
        }
    }
}
