using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Tack.App.Pinboard.Input;
using Tack.Core.Pinboard.Input;
using Windows.System;

namespace Tack.App.Pinboard.Feedback;

/// <summary>
/// The notice pill's Undo from the keyboard, while it is offered: Ctrl+Z
/// undoes, and Tab from the focused Undo button goes back to the board. Heard
/// on the root, even when handled, so Ctrl+Z works wherever focus is. UI thread only.
/// </summary>
static class UndoKeys
{
    public static void Wire(BoardContext board, NoticePill pill, NoticeLook look) =>
        board.Layers.Root.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler((_, e) =>
        {
            if (!pill.OffersUndo || !board.State.Revealed)
            {
                return;
            }
            if (e.Key == VirtualKey.Z && KeyboardModifiers.Held() == KeyModifiers.Ctrl)
            {
                if (!e.KeyStatus.WasKeyDown)
                {
                    pill.TryUndo();
                }
                e.Handled = true;
            }
            else if (!e.Handled && e.Key == VirtualKey.Tab && look.UndoFocused)
            {
                board.Parts.Keyboard.ReturnFocus();
                e.Handled = true;
            }
        }), true);
}
