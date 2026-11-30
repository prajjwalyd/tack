namespace Tack.Board.Theme;

/// <summary>
/// Which theme the board is drawn in: whatever Windows uses for apps, or one
/// forced (for pictures and the harness). High contrast, when Windows has it
/// on, wins over a forced light or dark.
/// </summary>
public enum ThemeChoice
{
    System,
    Light,
    Dark,
}
