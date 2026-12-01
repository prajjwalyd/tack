using Tack.Board.Keys;
using Tack.Core.Pinboard.Access;

namespace Tack.Board.Access;

/// <summary>
/// What a screen reader does to the board's elements, as the XAML board's
/// peers did it: selecting or focusing a print moves the keyboard's focus
/// there (the keyboard itself only if the board holds it), the Keep and
/// Unpin buttons press as clicks do, and the tip's close button takes the
/// focus and closes the tip. UI thread only.
/// </summary>
sealed class AccessActions(BoardContext board, BoardKeyboard keys, AccessScene scene)
{
    public void Select(AccessNode node)
    {
        if (scene.ItemOf(node) is { Leaving: false } item)
        {
            keys.Select(item);
        }
    }

    public void Focus(AccessNode node)
    {
        if (node.Part == AccessPart.TipClose)
        {
            keys.FocusTip();
            return;
        }
        Select(node);
    }

    public void Invoke(AccessNode node)
    {
        if (node.Part == AccessPart.TipClose)
        {
            keys.CloseTip();
            return;
        }
        if (scene.ItemOf(node) is not { Leaving: false } item)
        {
            return;
        }
        if (node.Part == AccessPart.Keep)
        {
            keys.Keep(item);
        }
        else if (node.Part == AccessPart.Unpin)
        {
            board.Actions.Discard(item.Id);
        }
    }
}
