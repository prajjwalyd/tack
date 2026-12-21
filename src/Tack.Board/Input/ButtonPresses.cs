using Tack.Board.Prints;
using Tack.Core.Pinboard.Input;
using Tack.Services.Pinboard;

namespace Tack.Board.Input;

/// <summary>
/// A hovered print's Keep and unpin buttons, as the XAML board's pointer
/// buttons: each brightens under the pointer, shrinks while held, and acts
/// on a click (the left button down and up on the same button): Keep toggles
/// keeping the print, the cross unpins it. UI thread only.
/// </summary>
sealed class ButtonPresses(BoardSight sight, IBoardActions actions)
{
    PrintItem? _item;
    HitPart _part;

    /// <summary>A button is held down.</summary>
    public bool Armed => _item is not null;

    /// <summary>The pointer is over <paramref name="part"/> of <paramref name="item"/>: its buttons brighten under it.</summary>
    public void Over(PrintItem item, HitPart part)
    {
        if (item.View is not { } view)
        {
            return;
        }
        view.Keep.Over = part == HitPart.Keep;
        view.Unpin.Over = part == HitPart.Unpin;
    }

    /// <summary>The left button went down on a shown button.</summary>
    public void Press(PrintItem item, HitPart part)
    {
        (_item, _part) = (item, part);
        if (Sprite(item, part) is { } button)
        {
            item.View!.PressButton(button, true);
        }
    }

    /// <summary>While held, the pointer moved over <paramref name="hit"/>: the button is lit only while the pointer is on it.</summary>
    public void Moved(BoardHit hit)
    {
        if (_item is { } item)
        {
            Over(item, sight.ItemOf(hit) == item && hit.Part == _part ? _part : HitPart.Print);
        }
    }

    /// <summary>A button came up over <paramref name="hit"/>: a click if it is the left one, on the button held.</summary>
    public void Release(BoardHit hit, bool left)
    {
        if (_item is not { } item)
        {
            return;
        }
        var part = _part;
        var click = left && sight.ItemOf(hit) == item && hit.Part == part;
        Cancel();
        if (!click || sight.Find(item.Id) is null)
        {
            return;
        }
        if (part == HitPart.Keep)
        {
            actions.SetKept(item.Id, !item.Print.Kept);
        }
        else
        {
            actions.Discard(item.Id);
        }
    }

    /// <summary>Lets go of a held button with nothing coming of it.</summary>
    public void Cancel()
    {
        if (_item is { } item && Sprite(item, _part) is { } button)
        {
            item.View!.PressButton(button, false);
        }
        _item = null;
    }

    /// <summary>A print left the board: a button held on it lets go.</summary>
    public void Forget(PrintItem item)
    {
        if (_item == item)
        {
            _item = null;
        }
    }

    static ButtonSprite? Sprite(PrintItem item, HitPart part) =>
        item.View is not { } view ? null : part == HitPart.Keep ? view.Keep : part == HitPart.Unpin ? view.Unpin : null;
}
