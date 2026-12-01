namespace Tack.Link.FromSettings;

/// <summary>Turns one of the on-or-off settings on or off.</summary>
public sealed record SetSwitch(SettingSwitch Which, bool On) : LinkMessage;
