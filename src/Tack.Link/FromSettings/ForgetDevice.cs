namespace Tack.Link.FromSettings;

/// <summary>Removes an allowed device, by its NetBird key: it has to ask again.</summary>
public sealed record ForgetDevice(string Key) : LinkMessage;
