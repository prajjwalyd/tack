using Tack.Core.Updates;

namespace Tack.Link.FromTack;

/// <summary>How updates stand changed: a check, a download's progress, an error.</summary>
public sealed record UpdateChanged(UpdateStatus Status) : LinkMessage;
