using Tack.Core.Appearance;

namespace Tack.Link.FromSettings;

/// <summary>The board colour.</summary>
public sealed record SetFelt(Felt Felt) : LinkMessage;
