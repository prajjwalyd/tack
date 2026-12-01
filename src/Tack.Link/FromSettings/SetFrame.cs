using Tack.Core.Appearance;

namespace Tack.Link.FromSettings;

/// <summary>The frame's finish.</summary>
public sealed record SetFrame(Frame Frame) : LinkMessage;
