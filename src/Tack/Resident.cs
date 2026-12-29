using Tack.Board;
using Tack.Core;
using Tack.Core.Captures;
using Tack.Core.Diagnostics;
using Tack.Core.Settings;
using Tack.Core.Storage;
using Tack.Core.Threading;
using Tack.Core.Updates;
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

namespace Tack;

/// <summary>
/// Tack running in the tray: the composition root. It opens no window until
/// there is something to show, and keeps running with none open. Startup
/// wires the services together in the order Tack 0.2 started them; the board
/// is the composition board (<see cref="BoardHost"/>), made only when it is
/// revealed. Settings is a program of its own (Tack.Settings.exe), which
/// Tack starts when it is opened. UI thread only.
/// </summary>
/// <param name="byHand">The person started Tack, rather than Windows or an update: Settings opens.</param>
sealed class Resident(AppIdentity identity, TackPaths paths, bool byHand)
{
    Storage? _storage;
    Unpinning? _unpinning;
    bool _quitting;
    HostWindow? _host;
    LoopQueue? _ui;
    Shortcuts? _shortcuts;
    Tray? _tray;
    ScreenshotFiles? _screenshots;
    CaptureFlow? _captures;
    BoardHost? _board;
    EdgePoller? _poller;
    SettingsHost? _settings;
    PhoneLink? _phone;
    Updater? _updater;

    public void Start()
    {
        _storage = new Storage(paths);
        var state = AppState.Load(_storage);
        _host = new HostWindow(identity.WindowName);
        // Signing out or shutting down ends Tack without Quit: write board.json then, as every exit does.
        SessionEnd.Follow(_host, () =>
        {
            try
            {
                _unpinning?.CommitPendingAsync().GetAwaiter().GetResult();
            }
            finally
            {
                _storage.Flush();
            }
        });
        var ui = _ui = new LoopQueue(_host);
        SynchronizationContext.SetSynchronizationContext(new LoopContext(ui));
        var feed = new BoardFeed(ui);
        var board = _board = new BoardHost();
        var saves = new PendingSaves();
        var files = new OwnedFiles(_storage, saves);
        var prints = new Prints(state, files, feed, ui);
        FileDrops? linked = null;
        var reveal = new Reveal(state, ui, board, feed, () =>
        {
            prints.AgeOut();
            _screenshots?.CheckOwned();
            linked?.CheckGone();
        });
        var unpinning = _unpinning = new Unpinning(state, _storage, saves, files, feed, reveal);
        var notices = new Notices(state, reveal, feed);
        var saving = new CaptureSaving(state, unpinning, saves, paths.Captures);
        _captures = new CaptureFlow(state, prints, files, saving, saves, reveal);
        var pinning = new Pinning(state, prints, _captures, reveal, notices, paths.Notes);
        var drops = new ImageDrops(prints, files, reveal, notices, paths.Captures);
        linked = new FileDrops(state, prints, unpinning, reveal, notices);
        // The board hears every change from here on; it makes its windows only when revealed.
        var surface = new CompositionBoard(ui, BoardActionsFor(state, saves, feed, ui, prints, unpinning, reveal, pinning, drops, linked),
            feed, new BoardOptions(Grace: DevSwitches.Grace(paths)));
        board.Start(surface, reveal);

        TackSettings settings;
        lock (state.Gate)
        {
            settings = state.Settings;
        }
        // Registered before the tray is built, so its menu can say if another app has one of them.
        _shortcuts = new Shortcuts(_host, settings, reveal, pinning);
        // Packaged, Windows starts the package's startup task, not the Run value.
        IAutostart autostart = TackPackage.Packaged ? new PackagedAutostart() : Autostart.For(identity);
        var changes = new SettingsChanges(state, reveal, feed, _shortcuts, autostart, ui);
        _phone = new PhoneLink(changes, ui);
        // Quit is how a started installer ends Tack: the tray icon goes and board.json is written.
        // A build run against other folders never updates either: it would install over the real Tack.
        // The Store build is updated by the Store.
        _updater = new Updater(changes, _storage, ui, Quit, BuildInfo.IsDevelopment || paths.FromHome || TackPackage.Packaged);
        _settings = new SettingsHost(identity, state, changes, reveal, new Previews(state, reveal, board, feed, ui), _phone, _updater, ui);
        _settings.Start();
        if (!TackPackage.Packaged)
        {
            void ShowUpdate() => surface.ShowUpdate(UpdateWords.BoardLabel(_updater.Status), () => _settings.Open("updates"));
            _updater.StatusChanged += ShowUpdate;
            ShowUpdate();
        }
        // A device asking shows Settings at its question, without taking the keyboard.
        _phone.DeviceAsks += () => _settings?.ShowQuietly(SettingsRoute.PhoneId);
        _tray = new Tray(_host, identity, reveal, unpinning, changes, _updater, _settings.Open, Quit);
        // The updater starts once the tray, which shows what it finds, is listening; its one automatic check is 45 s away.
        _updater.Start();
        // Keeps the Run value pointing at this exe if it was moved, unless this
        // is a build tried out against other folders.
        if (!paths.FromHome)
        {
            autostart.Refresh();
        }
        var restore = new Restore(state, prints, paths.Notes);
        restore.Start();
        // Starting reads board.json and every print's picture: the heap that grew for it is handed back once, as the board's release does.
        _ = restore.Done.ContinueWith(_ => ui.Post(() => GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true)), TaskScheduler.Default);
        _screenshots = new ScreenshotFiles(state, prints, unpinning, saves, reveal);
        _screenshots.Watch(ScreenshotsFolder.Find());
        _captures.Start(_host);
        // Serves the board to the person's phone now if the switch was left on.
        _phone.Start(new PhoneHost(state, saves, pinning, drops, _phone), feed);
        _poller = StartPoller(state, reveal);
        DevBoardShot.Start(state, reveal, restore.Done);
        DevSettingsOpen.Start(_host, _settings);
        // Tack started again while running (Start, the desktop): Settings opens, in front.
        _host.Listen(SecondLaunch.Message, (_, _) => _settings?.Open());
        // The very first start on this PC welcomes the person in Settings; a later one opens Settings only if it was made by hand.
        if (state.Welcomes)
        {
            changes.Change(s => s with { Welcome = true });
        }
        if (state.Welcomes || byHand)
        {
            _settings.Open();
        }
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
            new PrintMenu(state, commands, prints, unpinning, reveal, ui, _host!.Handle),
            new DragOutFlow(state, saves, unpinning, feed),
            pinning,
            drops,
            linked,
            new SnipTip(state));
    }

    /// <summary>The edge poller: reveals at the top edge and tucks when the pointer leaves the board.</summary>
    static EdgePoller StartPoller(AppState state, Reveal reveal)
    {
        var poller = new EdgePoller(state.Gate, state.View, () => state.Settings, SnippingTool.InFront);
        poller.RevealRequested += reveal.FromEdge;
        poller.TuckRequested += () =>
        {
            DevTrace.Write("reveal: the poller asks for a tuck");
            reveal.Tuck();
        };
        reveal.Attach(poller);
        poller.Start();
        return poller;
    }

    /// <summary>
    /// Stops looking for updates, taking in new prints and serving the phone board, writes whatever
    /// save is still waiting (board.json is written a moment after each change),
    /// and ends Tack. Whatever fails on the way, board.json is still written and Tack still ends.
    /// </summary>
    async void Quit()
    {
        if (_quitting)
        {
            return;
        }
        _quitting = true;
        try
        {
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
        }
        finally
        {
            try
            {
                _storage?.Flush();
                _tray?.Dispose();
                _board?.Dispose();
                _ui?.Close();
                _host?.Dispose();
            }
            finally
            {
                MessageLoop.Quit();
            }
        }
    }
}
