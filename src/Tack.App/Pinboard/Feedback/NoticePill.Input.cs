using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Tack.App.Pinboard.Input;
using Tack.Core.Pinboard.Input;
using Windows.System;

namespace Tack.App.Pinboard.Feedback;

sealed partial class NoticePill
{
    public bool FocusUndo() => _undo is not null && _look?.FocusUndo() == true;

    public bool TryUndo()
    {
        if (_undo is null)
        {
            return false;
        }
        Undo();
        return true;
    }

    void WireKeyboard() => Board.Layers.Root.AddHandler(UIElement.KeyDownEvent,
        new KeyEventHandler((_, e) =>
        {
            if (_undo is null || !Board.State.Revealed)
            {
                return;
            }
            if (e.Key == VirtualKey.Z && KeyboardModifiers.Held() == KeyModifiers.Ctrl)
            {
                if (!e.KeyStatus.WasKeyDown)
                {
                    TryUndo();
                }
                e.Handled = true;
            }
            else if (!e.Handled && e.Key == VirtualKey.Tab && _look?.UndoFocused == true)
            {
                Board.Parts.Keyboard.ReturnFocus();
                e.Handled = true;
            }
        }), true);
}
