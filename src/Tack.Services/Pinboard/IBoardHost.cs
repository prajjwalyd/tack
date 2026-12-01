namespace Tack.Services.Pinboard;

/// <summary>
/// The board's windows, as revealing and tucking move them: shown at a place,
/// moved, hidden. The board takes the pointer only where it is, so nothing
/// here makes a window click-through. What the board does inside its windows,
/// the app tells it through <see cref="BoardFeed"/>. UI thread only.
/// </summary>
public interface IBoardHost
{
    /// <summary>
    /// The window that takes the keyboard while the board is made, else 0. The
    /// board makes its windows on a reveal and lets go of them a while after a
    /// tuck, so this is asked each time, never kept.
    /// </summary>
    nint KeyboardWindow { get; }

    /// <summary>Shows the board at <paramref name="place"/>, not activated; a board not down is folded first.</summary>
    void ShowAt(Placement place);

    /// <summary>Moves the shown board to <paramref name="place"/>, the board as it is.</summary>
    void MoveTo(Placement place);

    /// <summary>The board has gone up: its windows may hide (a board that hides itself once folded does nothing).</summary>
    void Hide();
}
