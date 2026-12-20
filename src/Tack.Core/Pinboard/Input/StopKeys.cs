namespace Tack.Core.Pinboard.Input;

/// <summary>
/// The board's keys with its buttons, as a pure rule. Tab (Shift+Tab back)
/// goes round the places the keyboard can be (<see cref="KeyStop"/>): the
/// row, then whichever of the tip's close button, the broom and the notice's
/// Undo show now; with none of them, Tab stays in the row. On a button,
/// Enter or Space presses it, Esc still tucks, and the arrows, Home and End
/// go back to the row and move along it; the row's other keys, and those
/// with Ctrl that move the print itself, do nothing there, so nothing acts on
/// a print the focus is not on. Ctrl+Z undoes a
/// clear wherever the focus is, while Undo is offered, as the XAML board's
/// Ctrl+Z did. Everywhere else the keys are <see cref="KeyboardNav"/>'s.
/// </summary>
public static class StopKeys
{
    /// <summary>
    /// What <paramref name="key"/> does with the focus at <paramref name="on"/>
    /// (in the row at <paramref name="focused"/> of <paramref name="count"/>)
    /// and the buttons in <paramref name="shown"/> showing.
    /// </summary>
    public static KeyboardCommand Decide(BoardKey key, KeyModifiers modifiers, bool repeat, int focused, int count, KeyStop on, IReadOnlyCollection<KeyStop> shown)
    {
        var plain = (modifiers & (KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Win)) == 0;
        if (key == BoardKey.Z && modifiers == KeyModifiers.Ctrl && shown.Contains(KeyStop.Undo))
        {
            // Held down, it is taken but undoes only once.
            return new(repeat ? KeyboardAction.Stay : KeyboardAction.Undo);
        }
        if (!shown.Contains(on))
        {
            on = KeyStop.Row;
        }
        var stops = Order(shown);
        if (key == BoardKey.Tab && plain && stops.Count > 1)
        {
            var step = (modifiers & KeyModifiers.Shift) != 0 ? -1 : 1;
            var next = stops[(stops.IndexOf(on) + step + stops.Count) % stops.Count];
            return new(KeyboardAction.ToStop, (int)next);
        }
        if (on == KeyStop.Row)
        {
            return KeyboardNav.Decide(key, modifiers, repeat, focused, count);
        }
        return key switch
        {
            BoardKey.Enter or BoardKey.Space when plain && !repeat => new(KeyboardAction.Press, (int)on),
            BoardKey.Left or BoardKey.Right or BoardKey.Home or BoardKey.End or BoardKey.Escape =>
                KeyboardNav.Decide(key, modifiers, repeat, focused, count) is { Action: not KeyboardAction.Reorder } nav ? nav : new(KeyboardAction.Stay),
            // Taken, so the row's own keys never reach a print the focus is not on.
            BoardKey.None => new(KeyboardAction.None),
            _ => new(KeyboardAction.Stay),
        };
    }

    /// <summary>The row first, then the buttons that show, in Tab's order.</summary>
    static List<KeyStop> Order(IReadOnlyCollection<KeyStop> shown) =>
        [KeyStop.Row, .. Enum.GetValues<KeyStop>().Where(stop => stop != KeyStop.Row && shown.Contains(stop))];
}
