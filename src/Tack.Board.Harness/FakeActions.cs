using Tack.Core.Geometry;
using Tack.Core.Prints;
using Tack.Services.Pinboard;

namespace Tack.Board.Harness;

/// <summary>
/// The app as the harness plays it: every action the board asks for is
/// logged, and only what the board must see happen is done, in memory, and
/// said through the board's own <see cref="BoardFeed"/> as the app says it:
/// a copy stamps the check (the clipboard is never touched), Keep, unpin and
/// a move along the row change the synthetic row, and a drag out carries a
/// throwaway copy of the print in the harness's own temp folder (or, while a
/// drag is scripted, is never handed to OLE at all). Nothing is opened,
/// edited, pinned or recycled. UI thread only.
/// </summary>
sealed class FakeActions(BoardFeed feed, BoardLook look) : IBoardActions
{
    List<Print> _prints = [];
    nint _focus;
    nint? _previous;

    /// <summary>The prints as the fake app has them, in row order.</summary>
    public IReadOnlyList<Print> Prints => _prints;

    public BoardFeed Feed => feed;

    /// <summary>The prints the board is first given.</summary>
    public void Use(IReadOnlyList<Print> prints) => _prints = [.. prints];

    public BoardSnapshot Ready()
    {
        Log($"ready: {_prints.Count} prints");
        return new(_prints, look);
    }

    public void SetBoardRect(Rect? rect) => Log($"board rect {rect}");

    public void SetTip(Rect? rect) => Log($"tip {(rect is { } r ? $"{r} (the app holds the board down)" : "closed")}");

    public Task CopyAsync(string id)
    {
        Log($"copy {Name(id)} (fake: the clipboard is not touched)");
        feed.RaisePrintCopied(id);
        return Task.CompletedTask;
    }

    public void Open(string id) => Log($"open {Name(id)}");

    public void Edit(string id) => Log($"edit {Name(id)}");

    /// <summary>
    /// A drag is scripted (<see cref="PostedPointer"/>): a drag out it leads to
    /// is logged and marked, then ends at once, never handed to OLE, whose
    /// loop would follow the real pointer and drop at once, its button being up.
    /// </summary>
    public bool DryDragOut { get; set; }

    public Task<string?> DragOutAsync(string id)
    {
        if (Find(id) is not { } print)
        {
            Log($"drag out {id}: gone");
            return Task.FromResult<string?>(null);
        }
        if (DryDragOut)
        {
            Log($"drag out {Name(id)} (scripted: never handed to OLE)");
            feed.RaisePrintDragging(id);
            return Task.FromResult<string?>(null);
        }
        var path = Throwaway.Copy(print);
        Log($"drag out {Name(id)} as {path}");
        feed.RaisePrintDragging(id);
        return Task.FromResult<string?>(path);
    }

    public void DragOutEnded(string id, string? path)
    {
        Log($"drag out ended {Name(id)} ({path ?? "never started"})");
        feed.RaisePrintDragEnded(id);
    }

    public void Discard(string id) => Remove(id, Removal.Fall);

    /// <summary>
    /// Clear board as the app does it: the unkept prints leave the row at
    /// once and the board is handed them with an Undo that puts them back
    /// where they were. Nothing is recycled either way.
    /// </summary>
    public void Clear()
    {
        var cleared = _prints.Where(print => !print.Kept).ToList();
        Log($"clear {cleared.Count} prints");
        if (cleared.Count == 0)
        {
            return;
        }
        var before = _prints;
        _prints = [.. _prints.Where(print => print.Kept)];
        var undone = false;
        feed.RaiseCleared(cleared, Undo, () => Log(undone ? "clear dismissed after undo" : "clear committed (fake: nothing recycled)"));

        void Undo()
        {
            if (undone)
            {
                return;
            }
            undone = true;
            Log($"undo clear of {cleared.Count} prints");
            _prints = [.. before];
            foreach (var print in cleared)
            {
                feed.RaisePrintAdded(print, false, null);
            }
            feed.RaiseOrderChanged([.. _prints.Select(p => p.Id)]);
        }
    }

    /// <summary>Takes the print off the row, as the app does when it is unpinned (a fall) or its file went (quietly).</summary>
    public void Remove(string id, Removal how)
    {
        Log($"unpin {Name(id)} ({how})");
        _prints = [.. _prints.Where(print => print.Id != id)];
        feed.RaisePrintRemoved(id, how);
    }

    public void SetKept(string id, bool kept)
    {
        Log($"{(kept ? "keep" : "let go of")} {Name(id)}");
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var changed = _prints.Select(print => print.Id == id ? print with { KeptAt = kept ? now : null } : print).ToList();
        // Kept prints first, in the order they were kept; the rest as they were.
        _prints = [.. changed.Where(print => print.Kept).OrderBy(print => print.KeptAt), .. changed.Where(print => !print.Kept)];
        if (Find(id) is { } print)
        {
            feed.RaisePrintUpdated(print);
        }
        feed.RaiseOrderChanged([.. _prints.Select(print => print.Id)]);
    }

    /// <summary>The print moves along the row as the app moves it, within its group, and the board hears the new order.</summary>
    public void Move(string id, int index)
    {
        var from = _prints.FindIndex(print => print.Id == id);
        var (first, last) = RowPlaces.Group(_prints.Count(print => print.Kept), _prints.Count, from);
        var to = Math.Clamp(index, first, last);
        Log(from < 0 ? $"move {id}: gone" : $"move {Name(id)} from {from} to {to}");
        if (from < 0 || to == from)
        {
            return;
        }
        var print = _prints[from];
        _prints.RemoveAt(from);
        _prints.Insert(to, print);
        feed.RaiseOrderChanged([.. _prints.Select(p => p.Id)]);
    }

    /// <summary>A new print, first among the unkept ones, as the app pins one.</summary>
    public void Add(Print print, Flight? flight)
    {
        var kept = _prints.Count(p => p.Kept);
        _prints.Insert(kept, print);
        Log($"pinned {Name(print.Id)}{(flight is null ? "" : ", flying in")}");
        feed.RaisePrintAdded(print, true, flight);
        feed.RaiseOrderChanged([.. _prints.Select(p => p.Id)]);
    }

    public void ShowMenu(string id, (int X, int Y)? at) => Log($"menu {Name(id)} at {(at is { } point ? point.ToString() : "the pointer")}");

    public void PinText(string text) => Log($"pin text ({text.Length} chars): {Throwaway.Short(text)}");

    public void PinImage(string name, byte[] bytes) => Log($"pin image {name} ({bytes.Length} bytes)");

    public void PinFiles(IReadOnlyList<string> paths) => Log($"pin files: {string.Join(" | ", paths)}");

    /// <summary>
    /// With <c>--keyboard</c>, the board takes the keyboard as the app gives it:
    /// its input window is brought to the front, and the window that had the
    /// keyboard gets it back on the tuck. Without, it is refused, so measuring
    /// never moves the keyboard.
    /// </summary>
    public bool TakeFocus()
    {
        var window = KeyboardWindow();
        if (!TakesKeyboard || window == 0)
        {
            Log("take focus (fake: refused)");
            return false;
        }
        _focus = window;
        _previous = Windows.Foreground.Focus.Take(window);
        Log($"take focus: {(_previous is null ? "refused by Windows" : "taken")}");
        return _previous is not null;
    }

    public void Pressing(bool on) => Log(on ? "pressing" : "press let go");

    public void OfferingUndo(bool on) => Log(on ? "offering undo" : "undo gone");

    public void KeyboardLost() => Log("keyboard lost");

    public void ReleaseFocus()
    {
        Log("release focus");
        if (_focus != 0)
        {
            Windows.Foreground.Focus.GiveBack(_focus, _previous is { } p && p != _focus ? p : null);
            (_focus, _previous) = (0, null);
        }
    }

    /// <summary>Whether the board really takes the keyboard (<c>--keyboard</c>).</summary>
    public bool TakesKeyboard { get; init; }

    /// <summary>The board's window that takes the keyboard, once it is made.</summary>
    public Func<nint> KeyboardWindow { get; set; } = () => 0;

    public void Hide()
    {
        Log("hide");
        feed.RaiseTucking();
    }

    Print? Find(string id) => _prints.FirstOrDefault(print => print.Id == id);

    string Name(string id) => Find(id) is { } print ? $"{id[..Math.Min(8, id.Length)]} ({print.Kind}{(print.Kept ? ", kept" : "")})" : id;

    static void Log(string line) => HarnessLog.Write($"action: {line}");
}
