using Tack.Core.Diagnostics;
using Tack.Core.Geometry;
using Tack.Core.Reveal;
using Tack.Services.Pinboard;
using Tack.Windows.Input;

namespace Tack.Services;

/// <summary>
/// The app's side of what the board asks for, handed on to the service that
/// does each. Every call is made on the UI thread and returns at once: the
/// clipboard, the disk and the shell work on other threads, and a capture
/// still being written is waited for off the UI thread.
/// </summary>
public sealed class BoardActions(
    AppState state,
    Reveal reveal,
    Prints prints,
    Unpinning unpinning,
    PrintCommands commands,
    PrintMenu menu,
    DragOutFlow drag,
    Pinning pinning,
    ImageDrops drops,
    FileDrops linked,
    SnipTip tip) : IBoardActions
{
    /// <summary>
    /// The board hears every change through the feed from startup on, so this
    /// is the board as it stands when asked: prints the feed has brought
    /// already, or is still bringing, come again here and are only updated.
    /// </summary>
    public BoardSnapshot Ready()
    {
        lock (state.Gate)
        {
            return new BoardSnapshot([.. state.Board.Prints], BoardLook.Of(state.Settings));
        }
    }

    public void SetBoardRect(Rect? rect)
    {
        lock (state.Gate)
        {
            state.View.BoardRect = rect;
        }
    }

    /// <summary>The tip shows or closes; closed, it no longer keeps the board down, so the poller looks again.</summary>
    public void SetTip(Rect? rect)
    {
        tip.Set(rect);
        reveal.WakePoller();
    }

    public Task CopyAsync(string id) => commands.CopyAsync(id);

    public void Open(string id) => commands.Open(id);

    public void Edit(string id) => commands.Edit(id);

    /// <summary>Explorer on the print's folder with its file selected, as the menu's "Show in Explorer".</summary>
    public void ShowInFolder(string id) => commands.ShowInFolder(id);

    public Task<string?> DragOutAsync(string id) => drag.BeginAsync(id);

    public void DragOutEnded(string id, string? path) => drag.End(id, path);

    public void Discard(string id) => unpinning.Remove(id, Removal.Fall);

    public void Clear() => unpinning.ClearWithUndo();

    public void SetKept(string id, bool kept) => prints.SetKept(id, kept);

    public void Move(string id, int index) => prints.Move(id, index);

    public void ShowMenu(string id, (int X, int Y)? at) => menu.Show(id, at);

    public void PinText(string text) => pinning.PinDroppedText(text);

    public void PinImage(string name, byte[] bytes) => drops.Pin(name, bytes);

    public void PinFiles(IReadOnlyList<string> paths) => linked.Pin(paths);

    public bool TakeFocus()
    {
        lock (state.Gate)
        {
            if (!state.View.Shown)
            {
                return false;
            }
        }
        return reveal.Focus.Take();
    }

    /// <summary>
    /// Kept in the view, so no look tucks the board under a press. Nothing more
    /// on the release: the board's window then says if the pointer is off it.
    /// </summary>
    public void Pressing(bool on)
    {
        lock (state.Gate)
        {
            state.View.Pressing = on;
        }
    }

    /// <summary>
    /// Kept in the view, so the pointer leaving cannot take Undo away. Once
    /// Undo goes the poller looks again: a pointer off the board by then tucks
    /// it the leave delay later, as no window would say it left. Pressed, Undo
    /// brings its prints back at once, and they have the board stay (<see cref="Unpinning"/>).
    /// </summary>
    public void OfferingUndo(bool on)
    {
        lock (state.Gate)
        {
            state.View.UndoOffered = on;
        }
        if (!on)
        {
            reveal.WakePoller();
        }
    }

    /// <summary>A board the pointer never visited goes up (<see cref="View.LosingKeyboardTucks"/>) unless a click took the keyboard, which the poller decides on.</summary>
    public void KeyboardLost()
    {
        // Read now, as the window is activated: the button of a quick click is soon up again.
        var clicking = Pointer.ButtonHeld();
        lock (state.Gate)
        {
            if (!state.View.LosingKeyboardTucks(clicking))
            {
                return;
            }
        }
        DevTrace.Write("tuck: the board lost the keyboard");
        reveal.Tuck();
    }

    public void ReleaseFocus() => reveal.Focus.GiveBack();

    public void Hide() => reveal.Tuck();
}
