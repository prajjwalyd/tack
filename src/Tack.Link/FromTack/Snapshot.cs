using Tack.Core.Phone;
using Tack.Core.Updates;

namespace Tack.Link.FromTack;

/// <summary>
/// Tack's answer to <see cref="FromSettings.Hello"/>: everything Settings
/// shows, whole, so it can draw its first frame. After it, only what changes
/// is sent.
/// </summary>
/// <param name="Protocol">The protocol Tack speaks: the one Settings said.</param>
/// <param name="Version">Tack's version, as "0.3.1".</param>
/// <param name="Phone">The phone board, as its card and page show it; the QR code is left out (Settings makes it from the address).</param>
/// <param name="Monitor">Where Settings goes: under the board.</param>
/// <param name="FromStore">Tack is the Store build, which the Store updates: Settings shows no updates of its own.</param>
public sealed record Snapshot(
    int Protocol, string Version, SettingsView Settings, PhoneState Phone, UpdateStatus Update, BoardMonitor Monitor, bool FromStore = false) : LinkMessage;
