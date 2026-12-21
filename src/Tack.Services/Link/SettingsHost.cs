using Tack.Core;
using Tack.Core.Diagnostics;
using Tack.Core.Phone;
using Tack.Core.Threading;
using Tack.Core.Updates;
using Tack.Link;
using Tack.Link.FromTack;
using Tack.Windows.Foreground;

namespace Tack.Services.Link;

/// <summary>
/// Settings, as Tack sees it: a program of its own (Tack.Settings.exe),
/// started when Settings is opened and gone when it is closed, so it costs
/// Tack nothing in between. Opening it while it is open shows it at the page
/// asked for instead. While it is connected, every change of settings, of the
/// phone board and of updates is sent to it as it happens; what it asks is
/// done by <see cref="SettingsCommands"/>, and Tack stays the only one that
/// writes board.json. When it goes, however it goes, the board and the
/// shortcuts it held are let go. UI thread.
/// </summary>
public sealed class SettingsHost : IDisposable
{
    /// <summary>How long quitting waits for Settings to hear that it should close.</summary>
    static readonly TimeSpan s_closeWait = TimeSpan.FromMilliseconds(500);

    readonly AppIdentity _identity;
    readonly AppState _state;
    readonly SettingsChanges _settings;
    readonly Reveal _reveal;
    readonly IPhoneLink _phone;
    readonly IUpdater _updater;
    readonly SettingsServer _server;
    readonly SettingsCommands _commands;
    readonly SettingsProcess _process = new();
    LinkPeer? _peer;
    uint _pid;
    (string? Page, bool Quietly)? _waiting;

    public SettingsHost(
        AppIdentity identity, AppState state, SettingsChanges settings, Reveal reveal, Previews previews, IPhoneLink phone, IUpdater updater, IUiQueue ui)
    {
        (_identity, _state, _settings, _reveal, _phone, _updater) = (identity, state, settings, reveal, phone, updater);
        // Settings' window is the one in front as a switch in it is flipped.
        _commands = new SettingsCommands(settings, reveal, previews, phone, updater, () => Focus.FrontWindowOf(_pid));
        _server = new SettingsServer(ui);
        _server.Connected += OnConnected;
        _server.Received += OnReceived;
        _server.Disconnected += OnDisconnected;
        settings.Changed += SendSettings;
        phone.Changed += SendPhone;
        updater.StatusChanged += SendUpdate;
    }

    /// <summary>Starts listening for Settings.</summary>
    public void Start() => _server.Start(_identity.LinkName);

    /// <summary>
    /// Opens Settings with the keyboard focus, at <paramref name="page"/> if
    /// there is one (<see cref="Core.Settings.SettingsRoute"/>; null for the
    /// top of the list, or for where an open Settings already is). An open
    /// Settings comes to the front and moves under the board again.
    /// </summary>
    public void Open(string? page = null) => Show(page, quietly: false);

    /// <summary>
    /// Shows Settings at <paramref name="page"/> without taking the keyboard, so
    /// a key the person was about to press elsewhere cannot answer what it
    /// shows; with no focus, it does not hold the board. An open Settings stays
    /// where it is and flashes its taskbar button instead. For a device asking
    /// to use the board.
    /// </summary>
    public void ShowQuietly(string page) => Show(page, quietly: true);

    void Show(string? page, bool quietly)
    {
        if (_peer is { } peer)
        {
            if (!quietly)
            {
                // Tack may bring a window forward (the person just used its tray menu); Settings may only if Tack lets it.
                Focus.LetTakeForeground(_pid);
            }
            DevTrace.Write($"link: Settings is open; showing {page ?? "it"}{(quietly ? " quietly" : "")}");
            peer.Send(new ShowPage(page, quietly, SettingsViews.Monitor(_state)));
        }
        else if (_process.Starting)
        {
            // Shown once the Settings on its way connects; a request to take the keyboard wins.
            _waiting = (page ?? _waiting?.Page, quietly && (_waiting?.Quietly ?? true));
        }
        else
        {
            _process.Start(page, quietly);
        }
    }

    void OnConnected(LinkPeer peer, int pid)
    {
        (_peer, _pid) = (peer, (uint)pid);
        _process.Connected();
        peer.Send(SettingsViews.Snapshot(_settings, _phone, _updater, _state));
        if (_waiting is { } waiting)
        {
            _waiting = null;
            Show(waiting.Page, waiting.Quietly);
        }
    }

    void OnReceived(LinkMessage message)
    {
        DevTrace.Write($"link: Settings asks {message}");
        if (_peer is { } peer)
        {
            _commands.Apply(message, reply => peer.Send(reply));
        }
    }

    /// <summary>Settings went: whatever it held is let go, as closing its window did.</summary>
    void OnDisconnected()
    {
        _peer = null;
        _waiting = null;
        _settings.PauseShortcuts(false);
        _reveal.HoldForSettings(false);
    }

    void SendSettings() => _peer?.Send(new SettingsChanged(SettingsViews.View(_settings), _phone.State(_settings.Current.Phone)));

    void SendPhone() => _peer?.Send(new PhoneChanged(_phone.State(_settings.Current.Phone)));

    void SendUpdate() => _peer?.Send(new UpdateChanged(_updater.Status));

    /// <summary>Tack is quitting: Settings is told to close, and the pipe closes.</summary>
    public void Dispose()
    {
        _settings.Changed -= SendSettings;
        _phone.Changed -= SendPhone;
        _updater.StatusChanged -= SendUpdate;
        if (_peer is { } peer)
        {
            peer.Send(new CloseSettings());
            // Settings closes when the pipe does anyway; this only lets it hear why. Never waits long.
            peer.FinishAsync().Wait(s_closeWait);
            _peer = null;
        }
        _server.Dispose();
    }
}
