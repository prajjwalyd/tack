using Tack.Core.Geometry;
using Tack.Core.Prints;
using Tack.Core.Settings;
using Tack.Core.Threading;
using Tack.Services.Pinboard;

namespace Tack.Board.Harness;

/// <summary>
/// The app as the harness plays it: every action the board asks for is
/// logged, and only what the board must see happen is done, in memory, as
/// the app's feed would say it: a copy stamps the check (the clipboard is
/// never touched), Keep and unpin change the synthetic row, and a drag out
/// carries a throwaway copy of the print in the harness's own temp folder.
/// Nothing is opened, edited, pinned or recycled. UI thread only.
/// </summary>
sealed class FakeActions(IUiQueue ui) : IBoardActions
{
    List<Print> _prints = [];

    /// <summary>The board it plays the app for; set once the board is made.</summary>
    public CompositionBoard? Board { get; set; }

    /// <summary>The row as the fake app has it; the board is given it whenever it changes.</summary>
    public void Use(IReadOnlyList<Print> prints)
    {
        _prints = [.. prints];
        Board?.SetPrints(_prints);
    }

    public BoardSnapshot Ready() => new(_prints, BoardLook.Of(new TackSettings()));

    public void SetBoardRect(Rect? rect) => Log($"board rect {rect}");

    public void SetTip(Rect? rect) => Log($"tip {rect}");

    public Task CopyAsync(string id)
    {
        Log($"copy {Name(id)} (fake: the clipboard is not touched)");
        ui.Post(() => Board?.Copied(id));
        return Task.CompletedTask;
    }

    public void Open(string id) => Log($"open {Name(id)}");

    public void Edit(string id) => Log($"edit {Name(id)}");

    public Task<string?> DragOutAsync(string id)
    {
        if (Find(id) is not { } print)
        {
            Log($"drag out {id}: gone");
            return Task.FromResult<string?>(null);
        }
        var path = Throwaway(print);
        Log($"drag out {Name(id)} as {path}");
        ui.Post(() => Board?.DragStarted(id));
        return Task.FromResult<string?>(path);
    }

    public void DragOutEnded(string id, string? path)
    {
        Log($"drag out ended {Name(id)} ({path ?? "never started"})");
        ui.Post(() => Board?.DragEnded(id));
    }

    public void Discard(string id)
    {
        Log($"unpin {Name(id)}");
        Use([.. _prints.Where(print => print.Id != id)]);
    }

    /// <summary>Clear board, from main: this board has no broom yet, so it is only logged.</summary>
    public void Clear() => Log("clear");

    public void SetKept(string id, bool kept)
    {
        Log($"{(kept ? "keep" : "let go of")} {Name(id)}");
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var changed = _prints.Select(print => print.Id == id ? print with { KeptAt = kept ? now : null } : print).ToList();
        // Kept prints first, in the order they were kept; the rest as they were.
        Use([.. changed.Where(print => print.Kept).OrderBy(print => print.KeptAt), .. changed.Where(print => !print.Kept)]);
    }

    public void ShowMenu(string id, (int X, int Y)? at) => Log($"menu {Name(id)} at {(at is { } point ? point.ToString() : "the pointer")}");

    public void PinText(string text) => Log($"pin text ({text.Length} chars): {Short(text)}");

    public void PinImage(string name, byte[] bytes) => Log($"pin image {name} ({bytes.Length} bytes)");

    public void PinFiles(IReadOnlyList<string> paths) => Log($"pin files: {string.Join(" | ", paths)}");

    public bool TakeFocus()
    {
        Log("take focus (fake: refused)");
        return false;
    }

    public void ReleaseFocus() => Log("release focus");

    public void Hide()
    {
        Log("hide");
        Board?.Tuck();
    }

    Print? Find(string id) => _prints.FirstOrDefault(print => print.Id == id);

    string Name(string id) => Find(id) is { } print ? $"{id[..Math.Min(8, id.Length)]} ({print.Kind}{(print.Kept ? ", kept" : "")})" : id;

    /// <summary>A copy of the print to drag: its thumbnail, or a note's text, in the harness's own temp folder.</summary>
    static string Throwaway(Print print)
    {
        var folder = Path.Combine(Path.GetTempPath(), "tack-board-harness-drags");
        Directory.CreateDirectory(folder);
        if (print.Note is { } note)
        {
            var text = Path.Combine(folder, $"{FileName(print.Id)}.txt");
            File.WriteAllText(text, note.Link ?? note.Text);
            return text;
        }
        var picture = Path.Combine(folder, $"{FileName(print.Id)}.jpg");
        File.WriteAllBytes(picture, print.Thumb?.Jpeg ?? []);
        return picture;
    }

    /// <summary>An id as a file name: its first characters that a name may hold.</summary>
    static string FileName(string id) => new([.. id.Where(char.IsLetterOrDigit).Take(12)]);

    static string Short(string text) => text.Length <= 60 ? text.ReplaceLineEndings(" ") : text[..60].ReplaceLineEndings(" ") + "...";

    static void Log(string line) => HarnessLog.Write($"action: {line}");
}
