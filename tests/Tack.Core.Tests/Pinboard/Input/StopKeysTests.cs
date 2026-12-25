using Tack.Core.Pinboard.Input;

namespace Tack.Core.Tests.Pinboard.Input;

/// <summary>The keys with the board's buttons: Tab round the row, the tip's close, the broom and Undo; Enter or Space presses; Ctrl+Z undoes.</summary>
public class StopKeysTests
{
    static readonly KeyStop[] Tip = [KeyStop.Tip];
    static readonly KeyStop[] All = [KeyStop.Undo, KeyStop.Clear, KeyStop.Tip];

    static KeyboardCommand Press(BoardKey key, KeyStop on, KeyStop[]? shown = null, KeyModifiers mods = KeyModifiers.None, bool repeat = false) =>
        StopKeys.Decide(key, mods, repeat, focused: 1, count: 4, on, shown ?? Tip);

    static KeyboardCommand To(KeyStop stop) => new(KeyboardAction.ToStop, (int)stop);

    [Fact]
    public void Update_precedes_Clear_and_works_on_an_empty_board()
    {
        KeyStop[] both = [KeyStop.Clear, KeyStop.Update];
        Assert.Equal(To(KeyStop.Update), Press(BoardKey.Tab, KeyStop.Row, both));
        Assert.Equal(To(KeyStop.Clear), Press(BoardKey.Tab, KeyStop.Update, both));
        Assert.Equal(To(KeyStop.Update), Press(BoardKey.Tab, KeyStop.Clear, both, KeyModifiers.Shift));
        Assert.Equal(To(KeyStop.Update), StopKeys.Decide(BoardKey.Tab, KeyModifiers.None, false, -1, 0, KeyStop.Row, [KeyStop.Update]));
        Assert.Equal(new KeyboardCommand(KeyboardAction.Press, (int)KeyStop.Update), Press(BoardKey.Enter, KeyStop.Update, both));
        Assert.Equal(KeyboardAction.Stay, Press(BoardKey.Enter, KeyStop.Update, both, repeat: true).Action);
    }

    [Fact]
    public void Tab_and_Shift_Tab_go_between_the_row_and_the_close_button()
    {
        Assert.Equal(To(KeyStop.Tip), Press(BoardKey.Tab, KeyStop.Row));
        Assert.Equal(To(KeyStop.Row), Press(BoardKey.Tab, KeyStop.Tip));
        Assert.Equal(To(KeyStop.Tip), Press(BoardKey.Tab, KeyStop.Row, mods: KeyModifiers.Shift));
        Assert.True(Press(BoardKey.Tab, KeyStop.Row).ShowsRing);
    }

    [Fact]
    public void Tab_goes_round_every_button_that_shows_in_order_and_Shift_Tab_back()
    {
        Assert.Equal(To(KeyStop.Tip), Press(BoardKey.Tab, KeyStop.Row, All));
        Assert.Equal(To(KeyStop.Clear), Press(BoardKey.Tab, KeyStop.Tip, All));
        Assert.Equal(To(KeyStop.Undo), Press(BoardKey.Tab, KeyStop.Clear, All));
        Assert.Equal(To(KeyStop.Row), Press(BoardKey.Tab, KeyStop.Undo, All));
        Assert.Equal(To(KeyStop.Undo), Press(BoardKey.Tab, KeyStop.Row, All, KeyModifiers.Shift));
        Assert.Equal(To(KeyStop.Clear), Press(BoardKey.Tab, KeyStop.Row, [KeyStop.Clear]));
    }

    [Fact]
    public void With_no_button_showing_Tab_stays_in_the_row()
    {
        Assert.Equal(KeyboardAction.Stay, Press(BoardKey.Tab, KeyStop.Row, []).Action);
    }

    [Fact]
    public void A_focus_on_a_button_that_went_counts_as_the_row()
    {
        Assert.Equal(KeyboardAction.Unpin, Press(BoardKey.Delete, KeyStop.Undo, [KeyStop.Clear]).Action);
        Assert.Equal(To(KeyStop.Clear), Press(BoardKey.Tab, KeyStop.Undo, [KeyStop.Clear]));
    }

    [Fact]
    public void Enter_or_Space_press_the_focused_button_once_per_press()
    {
        Assert.Equal(new KeyboardCommand(KeyboardAction.Press, (int)KeyStop.Tip), Press(BoardKey.Enter, KeyStop.Tip));
        Assert.Equal(new KeyboardCommand(KeyboardAction.Press, (int)KeyStop.Clear), Press(BoardKey.Space, KeyStop.Clear, All));
        Assert.Equal(new KeyboardCommand(KeyboardAction.Press, (int)KeyStop.Undo), Press(BoardKey.Enter, KeyStop.Undo, All));
        Assert.NotEqual(KeyboardAction.Press, Press(BoardKey.Space, KeyStop.Tip, repeat: true).Action);
        Assert.NotEqual(KeyboardAction.Press, Press(BoardKey.Enter, KeyStop.Tip, mods: KeyModifiers.Ctrl).Action);
    }

    [Fact]
    public void Ctrl_Z_undoes_while_Undo_is_offered_wherever_the_focus_is()
    {
        Assert.Equal(KeyboardAction.Undo, Press(BoardKey.Z, KeyStop.Row, [KeyStop.Undo], KeyModifiers.Ctrl).Action);
        Assert.Equal(KeyboardAction.Undo, Press(BoardKey.Z, KeyStop.Clear, All, KeyModifiers.Ctrl).Action);
        Assert.Equal(KeyboardAction.Stay, Press(BoardKey.Z, KeyStop.Row, [KeyStop.Undo], KeyModifiers.Ctrl, repeat: true).Action);
        Assert.False(Press(BoardKey.Z, KeyStop.Row, [KeyStop.Clear], KeyModifiers.Ctrl).Handled);
        Assert.False(Press(BoardKey.Z, KeyStop.Row, [KeyStop.Undo]).Handled);
    }

    [Fact]
    public void The_arrows_and_Esc_still_work_from_a_button()
    {
        Assert.Equal(new KeyboardCommand(KeyboardAction.Move, 2), Press(BoardKey.Right, KeyStop.Tip));
        Assert.Equal(new KeyboardCommand(KeyboardAction.Move, 0), Press(BoardKey.Home, KeyStop.Clear, All));
        Assert.Equal(KeyboardAction.Tuck, Press(BoardKey.Escape, KeyStop.Undo, All).Action);
    }

    [Fact]
    public void The_row_s_keys_do_nothing_to_a_print_from_a_button()
    {
        Assert.Equal(KeyboardAction.Stay, Press(BoardKey.Delete, KeyStop.Tip).Action);
        Assert.Equal(KeyboardAction.Stay, Press(BoardKey.K, KeyStop.Clear, All).Action);
        Assert.Equal(KeyboardAction.Stay, Press(BoardKey.Menu, KeyStop.Undo, All).Action);
        Assert.Equal(KeyboardAction.Stay, Press(BoardKey.Right, KeyStop.Clear, All, KeyModifiers.Ctrl).Action);
        Assert.False(Press(BoardKey.None, KeyStop.Tip).Handled);
    }

    [Fact]
    public void In_the_row_the_keys_are_the_row_s_own()
    {
        Assert.Equal(KeyboardAction.Unpin, Press(BoardKey.Delete, KeyStop.Row).Action);
        Assert.Equal(KeyboardAction.Copy, Press(BoardKey.Enter, KeyStop.Row).Action);
        Assert.Equal(new KeyboardCommand(KeyboardAction.Reorder, 0), Press(BoardKey.Left, KeyStop.Row, mods: KeyModifiers.Ctrl));
        Assert.False(Press(BoardKey.Space, KeyStop.Row).Handled);
    }

    [Fact]
    public void Space_and_Z_are_board_keys()
    {
        Assert.Equal(BoardKey.Space, KeyboardNav.KeyOf(0x20));
        Assert.Equal(BoardKey.Z, KeyboardNav.KeyOf(0x5A));
    }
}
