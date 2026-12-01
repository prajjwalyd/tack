namespace Tack.Link.FromSettings;

/// <summary>Looks for a new version now; Tack answers with the status the check ends in (<see cref="FromTack.UpdateAnswer"/>).</summary>
/// <param name="Ask">This question's number, which the answer carries back.</param>
public sealed record CheckForUpdate(int Ask) : LinkMessage;
