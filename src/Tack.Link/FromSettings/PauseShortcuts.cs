namespace Tack.Link.FromSettings;

/// <summary>
/// Settings listens for a chord (true) or is done listening: Tack's shortcuts
/// let go meanwhile, so the chord reaches Settings. Tack also lets them come
/// back when Settings goes, however it goes.
/// </summary>
public sealed record PauseShortcuts(bool Paused) : LinkMessage;
