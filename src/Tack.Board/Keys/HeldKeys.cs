using Tack.Core.Pinboard.Input;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace Tack.Board.Keys;

/// <summary>The modifier keys held down as the key being handled went down: the thread's keyboard state, as the XAML board read it.</summary>
static class HeldKeys
{
    public static KeyModifiers Now()
    {
        var held = KeyModifiers.None;
        if (Down(VIRTUAL_KEY.VK_SHIFT))
        {
            held |= KeyModifiers.Shift;
        }
        if (Down(VIRTUAL_KEY.VK_CONTROL))
        {
            held |= KeyModifiers.Ctrl;
        }
        if (Down(VIRTUAL_KEY.VK_MENU))
        {
            held |= KeyModifiers.Alt;
        }
        if (Down(VIRTUAL_KEY.VK_LWIN) || Down(VIRTUAL_KEY.VK_RWIN))
        {
            held |= KeyModifiers.Win;
        }
        return held;
    }

    /// <summary>The high bit of the key's state: it is down.</summary>
    static bool Down(VIRTUAL_KEY key) => PInvoke.GetKeyState((int)key) < 0;
}
