namespace Tack.Link.FromSettings;

/// <summary>
/// Settings' first message: which protocol it speaks, and its process, which
/// Tack lets bring its window to the front when it is opened again. Tack
/// answers with a <see cref="FromTack.Snapshot"/>, or a
/// <see cref="FromTack.Mismatch"/> if the versions differ. Never changes shape.
/// </summary>
public sealed record Hello(int Protocol, int ProcessId) : LinkMessage;
