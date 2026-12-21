using Tack.Core.Phone;

namespace Tack.Link.FromTack;

/// <summary>The phone board changed by itself: NetBird, serving, or a device asking or giving up.</summary>
public sealed record PhoneChanged(PhoneState Phone) : LinkMessage;
