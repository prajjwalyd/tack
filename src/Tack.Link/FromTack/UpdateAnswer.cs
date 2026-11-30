using Tack.Core.Updates;

namespace Tack.Link.FromTack;

/// <summary>The status a check or an install ended in; null if it could not run at all.</summary>
public sealed record UpdateAnswer(int To, UpdateStatus? Status) : LinkMessage, ILinkReply;
