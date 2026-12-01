using Tack.Core.Pinboard.Input;

namespace Tack.Core.Tests.Pinboard.Input;

/// <summary>The keys while the one-time tip shows: Tab between the row and its close button, which Enter or Space presses.</summary>
public class TipKeysTests
{
    static KeyboardCommand Press(BoardKey key, bool onTip, KeyModifiers mods = KeyModifiers.None, bool repeat = false) =>
        TipKeys.Decide(key, mods, repeat, focused: 1, count: 4, onTip);

    [Fact]
    public void Tab_and_Shift_Tab_go_between_the_row_and_the_close_button()
    {
        Assert.Equal(KeyboardAction.ToTip, Press(BoardKey.Tab, onTip: false).Action);
        Assert.Equal(KeyboardAction.FromTip, Press(BoardKey.Tab, onTip: true).Action);
        Assert.Equal(KeyboardAction.ToTip, Press(BoardKey.Tab, onTip: false, KeyModifiers.Shift).Action);
        Assert.True(Press(BoardKey.Tab, onTip: false).ShowsRing);
    }

    [Fact]
    public void Enter_or_Space_on_the_close_button_close_the_tip_once_per_press()
    {
        Assert.Equal(KeyboardAction.CloseTip, Press(BoardKey.Enter, onTip: true).Action);
        Assert.Equal(KeyboardAction.CloseTip, Press(BoardKey.Space, onTip: true).Action);
        Assert.NotEqual(KeyboardAction.CloseTip, Press(BoardKey.Space, onTip: true, repeat: true).Action);
        Assert.NotEqual(KeyboardAction.CloseTip, Press(BoardKey.Enter, onTip: true, KeyModifiers.Ctrl).Action);
    }

    [Fact]
    public void The_arrows_and_Esc_still_work_from_the_close_button()
    {
        Assert.Equal(new KeyboardCommand(KeyboardAction.Move, 2), Press(BoardKey.Right, onTip: true));
        Assert.Equal(new KeyboardCommand(KeyboardAction.Move, 0), Press(BoardKey.Home, onTip: true));
        Assert.Equal(KeyboardAction.Tuck, Press(BoardKey.Escape, onTip: true).Action);
    }

    [Fact]
    public void The_row_s_keys_do_nothing_to_a_print_from_the_close_button()
    {
        Assert.Equal(KeyboardAction.Stay, Press(BoardKey.Delete, onTip: true).Action);
        Assert.Equal(KeyboardAction.Stay, Press(BoardKey.K, onTip: true).Action);
        Assert.Equal(KeyboardAction.Stay, Press(BoardKey.Menu, onTip: true).Action);
        Assert.False(Press(BoardKey.None, onTip: true).Handled);
    }

    [Fact]
    public void In_the_row_the_keys_are_the_row_s_own()
    {
        Assert.Equal(KeyboardAction.Unpin, Press(BoardKey.Delete, onTip: false).Action);
        Assert.Equal(KeyboardAction.Copy, Press(BoardKey.Enter, onTip: false).Action);
        Assert.False(Press(BoardKey.Space, onTip: false).Handled);
    }

    [Fact]
    public void Space_is_a_board_key()
    {
        Assert.Equal(BoardKey.Space, KeyboardNav.KeyOf(0x20));
    }
}
