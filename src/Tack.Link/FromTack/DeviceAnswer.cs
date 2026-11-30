namespace Tack.Link.FromTack;

/// <summary>Whether the answer of an <see cref="FromSettings.AnswerDevice"/> was given; not if the device had stopped asking.</summary>
public sealed record DeviceAnswer(int To, bool Given) : LinkMessage, ILinkReply;
