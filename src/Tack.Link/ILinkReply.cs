namespace Tack.Link;

/// <summary>
/// Tack's answer to a message that asked for one: <see cref="To"/> is the
/// asking message's number, so Settings matches each answer to its question
/// while other messages arrive in between.
/// </summary>
public interface ILinkReply
{
    int To { get; }
}
