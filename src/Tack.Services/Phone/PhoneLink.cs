using Tack.Core.Diagnostics;
using Tack.Core.NetBird;
using Tack.Core.Phone;
using Tack.Core.Phone.Serving;
using Tack.Core.Prints;
using Tack.Core.Threading;
using Tack.Services.Pinboard;

namespace Tack.Services.Phone;

/// <summary>
/// The board on the person's phone, over NetBird, for the app's whole life:
/// what Settings shows of it and the answers it gives, and who may get in.
/// Serving follows the switch and NetBird (<see cref="PhoneServing"/>);
/// the gate, which is not thread-safe, is used under this link's own lock.
/// </summary>
/// <remarks>
/// While the switch is on, NetBird tells Tack each change itself; with it
/// off, NetBird is looked at only when Settings shows the phone. Nothing polls. The
/// pages of allowed devices hear when the board's prints change, and a
/// device's own pages when it is answered, allowed or removed. The routes ask the gate from the server's
/// connections, on the thread pool. <see cref="Changed"/> and
/// <see cref="DeviceAsks"/> are raised on the UI thread.
/// </remarks>
public sealed class PhoneLink : IPhoneLink, IDisposable
{
    readonly SettingsChanges _settings;
    readonly IUiQueue _ui;
    readonly PhoneServing _serving;
    readonly Lock _lock = new();
    readonly PhoneGate _gate = new();

    /// <summary>The switch as last heard from the settings, to tell when it flips. UI thread only.</summary>
    bool _on;

    /// <summary>The allowed devices as last heard, to tell the pages when they change. UI thread only.</summary>
    IReadOnlyList<Device> _devices = [];

    /// <summary>The pages are about to be told the prints changed. UI thread only.</summary>
    bool _telling;

    /// <summary>The QR code for an address, made once per address. UI thread only.</summary>
    (string Address, QrMatrix? Qr)? _qr;

    public PhoneLink(SettingsChanges settings, IUiQueue ui)
    {
        (_settings, _ui) = (settings, ui);
        _serving = new PhoneServing(settings, ui, RaiseChanged, ClearGate);
    }

    public event Action? Changed;

    /// <summary>A device asks to use the board, for the first time this request: the person should see it. Raised on the UI thread.</summary>
    public event Action? DeviceAsks;

    /// <summary>
    /// Starts following the switch, with <paramref name="host"/> for the routes,
    /// and serves at once if the switch was left on. The pages listening hear
    /// of every change <paramref name="feed"/> tells the board about its
    /// prints. UI thread, once.
    /// </summary>
    public void Start(IPhoneHost host, BoardFeed feed)
    {
        _serving.Start(host);
        (_on, _devices) = (_settings.Current.Phone.On, _settings.Current.Phone.Devices);
        _settings.Changed += OnSettingsChanged;
        feed.PrintAdded += (_, _, _) => OnPrintsChanged();
        feed.PrintRemoved += (_, _) => OnPrintsChanged();
        feed.PrintUpdated += _ => OnPrintsChanged();
        feed.OrderChanged += _ => OnPrintsChanged();
        feed.Cleared += (_, _, _) => OnPrintsChanged();
        if (_on)
        {
            _serving.Nudge();
        }
    }

    public PhoneState State(PhoneSettings saved)
    {
        if (!saved.On)
        {
            _serving.Look();
        }
        var (netBird, address, error) = _serving.Now;
        IReadOnlyList<Asking> pending;
        lock (_lock)
        {
            _gate.Lapse(History.NowMs());
            pending = [.. _gate.Pending];
        }
        return new PhoneState
        {
            On = saved.On,
            NetBird = netBird,
            Serving = address is not null,
            Address = address,
            Qr = address is null ? null : QrFor(address),
            Error = error,
            Devices = saved.Devices,
            Pending = pending,
        };
    }

    public bool Answer(string key, bool allow)
    {
        var now = History.NowMs();
        string? name;
        lock (_lock)
        {
            name = _gate.Answer(key, allow, now);
        }
        if (name is not null && allow)
        {
            _settings.Change(s => s with { Phone = s.Phone.Allow(key, name, (ulong)now) });
        }
        if (name is not null)
        {
            // The device's page waits on its stream for this answer.
            _serving.TellDevice(key);
        }
        RaiseChanged();
        return name is not null;
    }

    /// <summary>How much longer the device with <paramref name="key"/> waits for the person's answer (<see cref="PhoneGate.WaitLeftMs"/>). Any thread.</summary>
    public TimeSpan? WaitLeft(string key)
    {
        long? ms;
        lock (_lock)
        {
            ms = _gate.WaitLeftMs(key, History.NowMs());
        }
        return ms is { } left ? TimeSpan.FromMilliseconds(left) : null;
    }

    /// <summary>A request from the page on <paramref name="peer"/> (<see cref="PhoneGate.Check"/>). Any thread.</summary>
    public Verdict Admit(Peer peer) => Decide(peer, static (gate, saved, who, code, now) => gate.Check(saved, who, code, now));

    /// <summary>A turned-down device asks again from its page (<see cref="PhoneGate.AskAgain"/>). Any thread.</summary>
    public Verdict AskAgain(Peer peer) => Decide(peer, static (gate, saved, who, code, now) => gate.AskAgain(saved, who, code, now));

    /// <summary>Stops serving and watching the network, for good: Tack is quitting. UI thread.</summary>
    public void Dispose()
    {
        _settings.Changed -= OnSettingsChanged;
        _serving.Dispose();
    }

    /// <summary>Puts <paramref name="peer"/>'s request to the gate with a fresh code; a device asking for the first time is shown to the person.</summary>
    Verdict Decide(Peer peer, Func<PhoneGate, PhoneSettings, Who, string, long, Verdict> rule)
    {
        var saved = _settings.Current.Phone;
        var who = new Who(peer.Key, peer.ShortName, peer.Fqdn, peer.Ip.ToString());
        Verdict verdict;
        lock (_lock)
        {
            verdict = rule(_gate, saved, who, AskCode.Fresh(), History.NowMs());
        }
        if (verdict is Verdict.Waiting { Asked: true })
        {
            DevTrace.Write("phone: a device asks to use the board");
            OnUi(() =>
            {
                Changed?.Invoke();
                DeviceAsks?.Invoke();
            });
        }
        return verdict;
    }

    /// <summary>The board stopped being served: the requests waiting on it go.</summary>
    void ClearGate()
    {
        lock (_lock)
        {
            _gate.Clear();
        }
    }

    /// <summary>
    /// The switch flipped, from Settings or the tray: serve or stop to match.
    /// A device allowed or removed: its own pages look again, and a removed
    /// one's streams end.
    /// </summary>
    void OnSettingsChanged()
    {
        var phone = _settings.Current.Phone;
        if (phone.On != _on)
        {
            _on = phone.On;
            _serving.Nudge();
        }
        if (!phone.Devices.SequenceEqual(_devices))
        {
            var keys = _devices.Select(d => d.Key).ToHashSet();
            keys.SymmetricExceptWith(phone.Devices.Select(d => d.Key));
            _devices = phone.Devices;
            foreach (var key in keys)
            {
                _serving.TellDevice(key);
            }
        }
    }

    /// <summary>
    /// The board's prints changed. A change comes as a few of the feed's
    /// events (a pin is its print, then the new order), queued on the UI
    /// thread one after another, so the pages are told once, after them.
    /// </summary>
    void OnPrintsChanged()
    {
        if (_telling)
        {
            return;
        }
        _telling = true;
        _ui.Post(() =>
        {
            _telling = false;
            _serving.TellPrints();
        });
    }

    QrMatrix? QrFor(string address)
    {
        if (_qr is not { } known || known.Address != address)
        {
            known = (address, QrEncoder.Encode(address));
            _qr = known;
        }
        return known.Qr;
    }

    void RaiseChanged() => OnUi(() => Changed?.Invoke());

    void OnUi(Action raise)
    {
        if (_ui.HasThreadAccess)
        {
            raise();
        }
        else
        {
            _ui.Post(() => raise());
        }
    }
}
