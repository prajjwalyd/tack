namespace Tack.Link.FromTack;

/// <summary>Tack is quitting: Settings closes. The pipe closing after it would close Settings too; this says it was meant.</summary>
public sealed record CloseSettings : LinkMessage;
