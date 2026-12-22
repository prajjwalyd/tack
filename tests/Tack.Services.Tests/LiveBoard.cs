using Tack.Core.Captures;
using Tack.Core.Prints;
using Tack.Core.Reveal;
using Tack.Core.Settings;
using Tack.Core.Storage;
using Tack.Core.Thumbnails;
using Tack.Services.Pinboard;
using Tack.Windows.Edge;

namespace Tack.Services.Tests;

/// <summary>
/// The app's own reveal and clear, wired as Tack wires them, over a board with
/// no windows: it goes down in the app's view alone. When it goes up is asked
/// of the poller's rules (<see cref="ShownWatch"/>) with the pointer off the
/// board, rather than waited for, so whatever this PC's mouse does meanwhile
/// changes nothing. Its files are in a folder of its own.
/// </summary>
sealed class LiveBoard : IDisposable
{
    readonly string _home = Path.Combine(Path.GetTempPath(), $"tack-services-{Guid.NewGuid():N}");
    readonly UiThread _ui = new();
    readonly ShownWatch _watch = new();
    readonly Storage _storage;
    readonly AppState _state;
    readonly Unpinning _unpinning;
    readonly BoardActions _actions;
    Action? _undo;

    public LiveBoard(RevealSpeed speed, bool flight = true)
    {
        _storage = new Storage(new TackPaths(Path.Combine(_home, "Roaming"), Path.Combine(_home, "Local")));
        _state = AppState.Load(_storage);
        _state.Settings = new TackSettings { Reveal = speed, Flight = flight, EdgeReveal = false };
        var feed = new BoardFeed(_ui);
        feed.Cleared += (_, undo, _) => _undo = undo;
        Reveal = new Reveal(_state, _ui, new NoBoard(), feed, () => { });
        var saves = new PendingSaves();
        _unpinning = new Unpinning(_state, _storage, saves, new OwnedFiles(_storage, saves), feed, Reveal);
        // Only what the clear and its Undo ask of the app.
        _actions = new BoardActions(_state, Reveal, null!, _unpinning, null!, null!, null!, null!, null!, null!, null!);
    }

    public Reveal Reveal { get; }

    /// <summary>A capture arrives where it was taken: the board comes down for it.</summary>
    public void Capture() => Reveal.ForCapture(Placement.At(0, 0));

    /// <summary>The pointer comes onto the board and leaves it, as the clear button is pressed: a print goes, and Undo is offered.</summary>
    public void ClearAPrint()
    {
        lock (_state.Gate)
        {
            _state.Board.Pin(Path.Combine(_home, "shot.png"), new Thumb([], 4, 4, null), Origin.Folder, Prints.Live(), History.NowMs());
        }
        _actions.OfferingUndo(true);
        Reveal.Visited();
        _unpinning.ClearWithUndo();
        OnUi(() => { });
    }

    /// <summary>Undo is pressed, as the notice slip does it: it goes first, and the poller looks, then the prints come back.</summary>
    public void Undo() => OnUi(() =>
    {
        _actions.OfferingUndo(false);
        GoesUpAt();
        _undo!();
    });

    /// <summary>Undo's time runs out: the slip goes with no word of the prints.</summary>
    public void UndoRunsOut() => OnUi(() => _actions.OfferingUndo(false));

    /// <summary>How long after <paramref name="act"/> starts the board goes up if nothing else happens; null if it stays down.</summary>
    public TimeSpan? StaysAfter(Action act)
    {
        var started = EdgePoller.Now;
        act();
        return GoesUpAt() - started;
    }

    /// <summary>One look of the poller's, the pointer off the board: when it goes up, on its clock.</summary>
    TimeSpan? GoesUpAt()
    {
        lock (_state.Gate)
        {
            return _watch.TuckAt(_state.View, EdgePoller.Now, pointer: null, clicked: false, _state.Settings.Reveal.LeaveDelay());
        }
    }

    void OnUi(Action work)
    {
        using var done = new ManualResetEventSlim();
        _ui.Post(() =>
        {
            work();
            done.Set();
        });
        done.Wait(TestContext.Current.CancellationToken);
    }

    public void Dispose()
    {
        _ui.Dispose();
        _storage.Flush();
        try
        {
            Directory.Delete(_home, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Left for the temp folder's own clean-up.
        }
    }
}
