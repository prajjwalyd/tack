using Tack.Board.Keys;
using Tack.Core.Pinboard.Access;
using Tack.Core.Pinboard.Input;

namespace Tack.Board.Access;

/// <summary>
/// What a screen reader does to the board's elements: selecting or focusing a
/// print moves the keyboard's focus there (the keyboard itself only if the
/// board holds it), the Keep and Unpin buttons press as clicks do, and the
/// board's own buttons (the tip's close, the broom, the notice's Undo) take the
/// focus and press. UI thread only.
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
        if (StopOf(node) is { } stop)
        {
            keys.FocusStop(stop);
            return;
        }
        Select(node);
    }

    public void Invoke(AccessNode node)
    {
        if (StopOf(node) is { } stop)
        {
            keys.Buttons.Press(stop);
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

    static KeyStop? StopOf(AccessNode node) => node.Part switch
    {
        AccessPart.TipClose => KeyStop.Tip,
        AccessPart.Update => KeyStop.Update,
        AccessPart.Clear => KeyStop.Clear,
        AccessPart.Undo => KeyStop.Undo,
        _ => null,
    };
}
