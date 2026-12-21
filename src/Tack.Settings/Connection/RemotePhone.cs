using Tack.Core.Phone;
using Tack.Link.FromSettings;
using Tack.Link.FromTack;

namespace Tack.Settings.Connection;

/// <summary>
/// The phone board as Settings sees it: what Tack last sent, word when it
/// changes for a reason of its own (NetBird, serving, a device asking), and
/// the person's answer to a device asking, which Tack gives. The QR code is
/// made here from the address, once per address, since Tack does not send it.
/// UI thread.
/// </summary>
sealed class RemotePhone
{
    readonly TackLink _link;
    PhoneState _state;
    (string Address, QrMatrix? Qr)? _qr;

    public RemotePhone(TackLink link)
    {
        (_link, _state) = (link, link.First.Phone);
        link.Received += message =>
        {
            switch (message)
            {
                case SettingsChanged changed:
                    // The settings render the phone card and page again, with this.
                    _state = changed.Phone;
                    break;
                case PhoneChanged changed:
                    _state = changed.Phone;
                    Changed?.Invoke();
                    break;
            }
        };
    }

    /// <summary>The phone board changed for a reason of its own.</summary>
    public event Action? Changed;

    /// <summary>The state now, with the switch and devices of <paramref name="saved"/>, the settings being shown.</summary>
    public PhoneState State(PhoneSettings saved) =>
        _state with { On = saved.On, Devices = saved.Devices, Qr = _state.Address is { } address ? QrFor(address) : null };

    /// <summary>
    /// Gives the person's answer about the device asking with
    /// <paramref name="key"/>. False if it could not be given: the device
    /// stopped asking, or Tack is gone.
    /// </summary>
    public async Task<bool> AnswerAsync(string key, bool allow) =>
        (await _link.AskAsync<DeviceAnswer>(ask => new AnswerDevice(ask, key, allow)))?.Given ?? false;

    /// <summary>The same code for the same address, so the page draws it once.</summary>
    QrMatrix? QrFor(string address)
    {
        if (_qr is not { } known || known.Address != address)
        {
            known = (address, QrEncoder.Encode(address));
            _qr = known;
        }
        return known.Qr;
    }
}
