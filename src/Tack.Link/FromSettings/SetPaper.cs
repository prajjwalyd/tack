using Tack.Core.Appearance;

namespace Tack.Link.FromSettings;

/// <summary>The note paper's colour.</summary>
public sealed record SetPaper(NotePaper Paper) : LinkMessage;
