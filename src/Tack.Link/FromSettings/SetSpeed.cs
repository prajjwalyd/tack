using Tack.Core.Reveal;

namespace Tack.Link.FromSettings;

/// <summary>How soon the board appears at the top edge and how quickly it moves.</summary>
public sealed record SetSpeed(RevealSpeed Speed) : LinkMessage;
