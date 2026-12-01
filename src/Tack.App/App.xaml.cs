using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Tack.App.Pinboard;
using Tack.Core;
using Tack.Core.Captures;
using Tack.Core.Diagnostics;
using Tack.Core.Settings;
using Tack.Core.Storage;
using Tack.Core.Threading;
using Tack.Services;
using Tack.Services.Link;
using Tack.Services.Phone;
using Tack.Services.Pinboard;
using Tack.Services.Updates;
using Tack.Windows.Edge;
using Tack.Windows.Host;
using Tack.Windows.Screenshots;
using Tack.Windows.Snips;
using Tack.Windows.Startup;

namespace Tack.App;

/// <summary>
/// Tack running in the tray. It opens no window until there is something to
/// show, and keeps running with none open. Startup wires the few services
/// together in the order Tack 0.2 started them. Settings is a program of its
/// own (Tack.Settings.exe), which Tack starts when it is opened.
/// </summary>
public partial class App : Application
{
    readonly AppIdentity _identity;
    readonly TackPaths _paths;
    Storage? _storage;
    Unpinning? _unpinning;
    bool _quitting;
    HostWindow? _host;
    Shortcuts? _shortcuts;
    Tray? _tray;
    ScreenshotFiles? _screenshots;
    CaptureFlow? _captures;
    BoardWindow? _board;
    EdgePoller? _poller;
    SettingsHost? _settings;
    PhoneLink? _phone;
    Updater? _updater;

    public App(AppIdentity identity, TackPaths paths)
    {
        (_identity, _paths) = (identity, paths);
        InitializeComponent();
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;
        UnhandledException += (_, e) => DevTrace.Write($"unhandled on the UI thread: {e.Exception}");
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _storage = new Storage(_paths);
        var state = AppState.Load(_storage);
        _host = new HostWindow();
        // Signing out or shutting down ends Tack without Quit: write board.json then, as 0.2 did on every exit.
        SessionEnd.Follow(_host, () =>
        {
            _unpinning?.CommitPendingAsync().GetAwaiter().GetResult();
            _storage.Flush();
        });
        var ui = new DispatcherUiQueue(DispatcherQueue.GetForCurrentThread());
        // The board hears every change from here on; it is made hidden now, so the first reveal draws at once.
        var feed = new BoardFeed(ui);
        _board = new BoardWindow();
        var saves = new PendingSaves();
        var files = new OwnedFiles(_storage, saves);
        var prints = new Prints(state, files, feed, ui);
        var unpinning = new Unpinning(state, _storage, saves, files, feed);
        _unpinning = unpinning;
        _board.Closed += (_, _) => Quit();
        FileDrops? linked = null;
        var reveal = new Reveal(state, ui, _board, feed, () =>
        {
            prints.AgeOut();
            _screenshots?.CheckOwned();
            linked?.CheckGone();
        });
        var notices = new Notices(state, reveal, feed);
        var saving = new CaptureSaving(state, unpinning, saves, _paths.Captures);
        _captures = new CaptureFlow(state, prints, files, saving, saves, reveal);
        var pinning = new Pinning(state, prints, _captures, reveal, notices, _paths.Notes);
        var drops = new ImageDrops(prints, files, reveal, notices, _paths.Captures);
        linked = new FileDrops(state, prints, unpinning, reveal, notices);
        _board.Start(BoardActionsFor(state, saves, feed, ui, prints, unpinning, reveal, pinning, drops, linked), feed);

        TackSettings settings;
        lock (state.Gate)
        {
            settings = state.Settings;
        }
        // Registered before the tray is built, as 0.2 did, so its menu can one
        // day say if another app has one of them.
        _shortcuts = new Shortcuts(_host, settings, reveal, pinning);
        var autostart = Autostart.For(_identity);
        var changes = new SettingsChanges(state, reveal, feed, _shortcuts, autostart, ui);
        _phone = new PhoneLink(changes, ui);
        // Quit is how a started installer ends Tack: the tray icon goes and board.json is written.
        // A build run against other folders never updates either: it would install over the real Tack.
        _updater = new Updater(changes, _storage, ui, Quit, BuildInfo.IsDevelopment || _paths.FromHome);
        _settings = new SettingsHost(_identity, state, changes, reveal, _phone, _updater, ui);
        _settings.Start();
        // A device asking shows Settings at its question, without taking the keyboard.
        _phone.DeviceAsks += () => _settings?.ShowQuietly(SettingsRoute.PhoneId);
        _tray = new Tray(_host, _identity, reveal, unpinning, changes, _updater, _settings.Open, Quit);
        // As in 0.2, the updater starts once the tray exists: its one automatic check is 45 s away.
        _updater.Start();
        // Keeps the Run value pointing at this exe if it was moved, unless this
        // is a build tried out against other folders.
        if (!_paths.FromHome)
        {
            autostart.Refresh();
        }
        var restore = new Restore(state, prints, _paths.Notes);
        restore.Start();
        _screenshots = new ScreenshotFiles(state, prints, unpinning, saves, reveal);
        _screenshots.Watch(ScreenshotsFolder.Find());
        _captures.Start(_host);
        // Serves the board to the person's phone now if the switch was left on.
        _phone.Start(new PhoneHost(state, saves, pinning, drops, _phone));
        _poller = StartPoller(state, reveal, feed);
        DevBoardShot.Start(state, reveal, restore.Done);
        DevSettingsOpen.Start(_host, _settings);
    }

    /// <summary>What the board asks of the app, each command handed to the service that does it.</summary>
    BoardActions BoardActionsFor(
        AppState state, PendingSaves saves, BoardFeed feed, IUiQueue ui,
        Prints prints, Unpinning unpinning, Reveal reveal, Pinning pinning, ImageDrops drops, FileDrops linked)
    {
        var commands = new PrintCommands(state, saves, prints, feed);
        return new BoardActions(
            state,
            reveal,
            prints,
            unpinning,
            commands,
            new PrintMenu(state, commands, prints, unpinning, ui, _host!.Handle),
            new DragOutFlow(state, saves, unpinning, feed),
            pinning,
            drops,
            linked,
            new SnipTip(state));
    }

    /// <summary>The edge poller: reveals at the top edge, tucks when the pointer leaves, flips click-through.</summary>
    static EdgePoller StartPoller(AppState state, Reveal reveal, BoardFeed feed)
    {
        var poller = new EdgePoller(state.Gate, state.View, () => state.Settings, SnippingTool.InFront);
        poller.RevealRequested += () => reveal.Show(Tack.Core.Reveal.RevealReason.Edge);
        poller.TuckRequested += () =>
        {
            DevTrace.Write("reveal: the poller asks for a tuck");
            reveal.Tuck();
        };
        poller.ClickThroughChanged += reveal.SetClickThrough;
        poller.PointerLeft += feed.RaisePointerLeft;
        reveal.Attach(poller);
        poller.Start();
        return poller;
    }

    /// <summary>
    /// Stops looking for updates, taking in new prints and serving the phone board, writes whatever
    /// save is still waiting (board.json is written a moment after each change),
    /// and ends Tack.
    /// </summary>
    async void Quit()
    {
        if (_quitting)
        {
            return;
        }
        _quitting = true;
        _settings?.Dispose();
        _updater?.Dispose();
        _phone?.Dispose();
        _poller?.Dispose();
        _captures?.Dispose();
        _screenshots?.Dispose();
        _shortcuts?.Dispose();
        if (_unpinning is not null)
        {
            await _unpinning.CommitPendingAsync();
        }
        _storage?.Flush();
        _tray?.Dispose();
        _board?.Close();
        _host?.Dispose();
        Exit();
    }
}
