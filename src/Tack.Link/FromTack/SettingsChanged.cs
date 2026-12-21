using Tack.Core.Phone;

namespace Tack.Link.FromTack;

/// <summary>
/// A setting, Start with Windows or the shortcuts changed, from Settings, the
/// tray or anywhere else. The phone board comes along, since its switch and
/// devices are settings.
/// </summary>
public sealed record SettingsChanged(SettingsView Settings, PhoneState Phone) : LinkMessage;
