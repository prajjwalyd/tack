namespace Tack.Services.Pinboard;

/// <summary>
/// The window the board is drawn in, as revealing and tucking move it: shown
/// at a place, moved, hidden. What the board does inside it, the app tells it
/// through <see cref="BoardFeed"/>. UI thread only, but for <see cref="Handle"/>.
/// </summary>
public interface IBoardHost
{
    /// <summary>The window, for what Tack sets on it directly: click-through and the keyboard.</summary>
    nint Handle { get; }

    /// <summary>Shows the window at <paramref name="place"/>, click-through and not activated; a board not down is folded first.</summary>
    void ShowAt(Placement place);

    /// <summary>Moves the shown window to <paramref name="place"/>, the board as it is.</summary>
    void MoveTo(Placement place);

    /// <summary>Hides the window, once the board has gone up.</summary>
    void Hide();
}
