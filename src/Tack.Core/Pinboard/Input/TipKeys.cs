namespace Tack.Core.Pinboard.Input;

/// <summary>
/// The board's keys while the one-time tip shows, as a pure rule: Tab (with
/// or without Shift) moves the focus between the row and the tip's close
/// button, the only two places the keyboard can be. On the close button,
/// Enter or Space presses it, Esc still tucks, and the arrows, Home and End
/// go back to the row and move along it; the row's other keys do nothing
/// there, so nothing acts on a print the focus is not on. Everywhere else the
/// keys are <see cref="KeyboardNav"/>'s.
/// </summary>
public static class TipKeys
{
    /// <summary>
    /// What <paramref name="key"/> does while the tip shows, with the focus on
    /// its close button (<paramref name="onTip"/>) or in the row at
    /// <paramref name="focused"/> of <paramref name="count"/>.
    /// </summary>
    public static KeyboardCommand Decide(BoardKey key, KeyModifiers modifiers, bool repeat, int focused, int count, bool onTip)
    {
        var plain = (modifiers & (KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Win)) == 0;
        if (key == BoardKey.Tab && plain)
        {
            return new(onTip ? KeyboardAction.FromTip : KeyboardAction.ToTip);
        }
        if (!onTip)
        {
            return KeyboardNav.Decide(key, modifiers, repeat, focused, count);
        }
        return key switch
        {
            BoardKey.Enter or BoardKey.Space when plain && !repeat => new(KeyboardAction.CloseTip),
            BoardKey.Left or BoardKey.Right or BoardKey.Home or BoardKey.End or BoardKey.Escape =>
                KeyboardNav.Decide(key, modifiers, repeat, focused, count),
            // Taken, so the row's own keys never reach a print the focus is not on.
            BoardKey.None => new(KeyboardAction.None),
            _ => new(KeyboardAction.Stay),
        };
    }
}
