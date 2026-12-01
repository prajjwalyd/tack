namespace Tack.Link.FromTack;

/// <summary>
/// Tack's answer to a <see cref="FromSettings.Hello"/> with another protocol:
/// the one Tack speaks. Tack closes the pipe after it. Never changes shape.
/// </summary>
public sealed record Mismatch(int Protocol) : LinkMessage;
