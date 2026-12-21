namespace Tack.Link.FromSettings;

/// <summary>
/// Tries both shortcuts at once ("Win+Alt+S", empty for off): Tack keeps them
/// only if both are valid and free, and answers how each fared
/// (<see cref="FromTack.ShortcutsAnswer"/>).
/// </summary>
/// <param name="Ask">This question's number, which the answer carries back.</param>
public sealed record SetShortcuts(int Ask, string Toggle, string Pin) : LinkMessage;
