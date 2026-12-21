using Tack.Core.Shortcuts;

namespace Tack.Link.FromTack;

/// <summary>How each shortcut of a <see cref="FromSettings.SetShortcuts"/> fared; they were kept only if <see cref="ShortcutPair.AllWork"/>.</summary>
public sealed record ShortcutsAnswer(int To, ShortcutPair Result) : LinkMessage, ILinkReply;
