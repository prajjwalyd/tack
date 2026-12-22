using Tack.Core.Reveal;

namespace Tack.Link.FromSettings;

/// <summary>How soon the board appears at the top edge, how fast it moves and how long it stays.</summary>
public sealed record SetSpeed(RevealSpeed Speed) : LinkMessage;
