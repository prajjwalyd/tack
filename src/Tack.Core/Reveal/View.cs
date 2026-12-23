using Tack.Core.Geometry;

namespace Tack.Core.Reveal;

/// <summary>
/// The board on screen: whether it is revealed, why, where its window is,
/// where it takes the pointer and what holds it down. Plain state shared by
/// the pointer poller, the board window and the reveal logic, under the app's lock.
/// </summary>
public sealed class View
{
    /// <summary>The board area at the top of the window (board, frame and prints), logical px.</summary>
    public const double StripHeight = 176.0;

    /// <summary>Revealed, or about to be. Cleared the moment a tuck starts, though the window stays up for the slide.</summary>
    public bool Shown { get; set; }

    /// <summary>Bumped on every reveal and tuck, so a late hide never hides a board revealed again meanwhile.</summary>
    public ulong Generation { get; set; }

    public RevealReason Reason { get; set; } = RevealReason.Edge;

    /// <summary>Revealed by the hotkey or the tray: the leave timer waits until the pointer has been over the board once, or Settings has held it and let go.</summary>
    public bool StayOpen { get; set; }

    /// <summary>End of a peek (<see cref="Peek"/>), on the monotonic clock; after it the board tucks unless the pointer came over it.</summary>
    public TimeSpan? PeekUntil { get; set; }

    /// <summary>The pointer has been over the board since it was revealed, or since the last peek started.</summary>
    public bool Entered { get; set; }

    /// <summary>After a tuck the pointer has to leave the top edge before the edge can bring the board back.</summary>
    public bool EdgeArmed { get; set; } = true;

    /// <summary>The window's top-left on screen and its size, physical px.</summary>
    public (int X, int Y) WindowPos { get; set; }

    public (int W, int H) WindowSize { get; set; }

    /// <summary>The board, relative to the window, physical px.</summary>
    public Rect? BoardRect { get; set; }

    /// <summary>The one-time tip hanging under the board, relative to the window. Clickable like the board.</summary>
    public Rect? Tip { get; set; }

    /// <summary>
    /// Fresh from the edge, the way from the strip the pointer rested on to the
    /// board (<see cref="EdgeApproach"/>), relative to the window: it keeps the
    /// board down as the board does, until the pointer reaches the board.
    /// </summary>
    public Rect? Approach { get; set; }

    /// <summary>
    /// Fresh from the edge, the strip the pointer rested on (screen px), which
    /// counts as on the way for as long as the way does, even where it lies
    /// above the board's window (a taskbar docked at the top).
    /// </summary>
    public Rect? Strip { get; set; }

    /// <summary>Id of the print being dragged out, if any.</summary>
    public string? Dragging { get; set; }

    public bool MenuOpen { get; set; }

    /// <summary>
    /// A press on the board holds the pointer (a capture) until its button
    /// comes up: the board stays down meanwhile, wherever the pointer goes and
    /// whatever comes to the front, as under a drag out.
    /// </summary>
    public bool Pressing { get; set; }

    /// <summary>
    /// The notice offers Undo after a clear: the board stays down meanwhile,
    /// wherever the pointer goes, so leaving it cannot take Undo away. A click
    /// elsewhere, a full-screen app or a tuck asked for still send it up.
    /// </summary>
    public bool UndoOffered { get; set; }

    /// <summary>Settings has the keyboard focus and holds the board down, so changes show live.</summary>
    public bool SettingsHeld { get; set; }

    /// <summary>A full-screen app is in front on the monitor last asked about: the board's while it is down, the edge's the pointer reached, or a new print's.</summary>
    public bool Fullscreen { get; set; }

    /// <summary>What is in front is Snipping Tool's own overlay: it keeps the edge from revealing, but never holds back a new capture's board.</summary>
    public bool Snipping { get; set; }

    /// <summary>
    /// Starts a tuck: the new generation, or null if the board is not shown.
    /// Everything that kept it open is forgotten, the Settings hold too: a tuck
    /// is the user's say or a full-screen app's. A press ends with it: the
    /// board lets the pointer go as it goes up. So does Undo: the notice goes
    /// with the board.
    /// </summary>
    public ulong? Tuck()
    {
        if (!Shown)
        {
            return null;
        }
        Shown = false;
        Generation++;
        StayOpen = false;
        PeekUntil = null;
        EdgeArmed = false;
        Tip = null;
        (Approach, Strip) = (null, null);
        SettingsHeld = false;
        Pressing = false;
        UndoOffered = false;
        return Generation;
    }

    /// <summary>
    /// The board lost the keyboard it took for a shortcut's reveal (another
    /// window was activated): with no mouse button held (the keyboard, or a
    /// program) it goes up, as on a click elsewhere, while the pointer has not
    /// visited it and nothing holds it (a drag out, the menu, Settings).
    /// Activated by a click (<paramref name="clicking"/>), it is the click's
    /// to decide, as is any click that brings another window forward
    /// (<see cref="ShownWatch"/>), which spares a press on the taskbar: the
    /// tray icon toggles the board itself when the button comes up.
    /// </summary>
    public bool LosingKeyboardTucks(bool clicking) => !clicking && Shown && StayOpen && Dragging == null && !MenuOpen && !SettingsHeld;

    /// <summary>
    /// Something came to be seen (a new print, those Undo brings back, a notice):
    /// the board stays down on its own until <paramref name="until"/>, or longer
    /// if a longer peek already runs. A visit before does not count, so the board
    /// does not go up under it; one after does.
    /// </summary>
    public void Peek(TimeSpan until)
    {
        Entered = false;
        if ((PeekUntil ?? TimeSpan.Zero) < until)
        {
            PeekUntil = until;
        }
    }

    /// <summary>
    /// The pointer came onto the board: visited, it leaves like any other
    /// reveal, and the way from the edge no longer counts.
    /// </summary>
    public void Visit()
    {
        Entered = true;
        StayOpen = false;
        (Approach, Strip) = (null, null);
    }

    /// <summary>
    /// Settings gains (<paramref name="on"/>) or loses the keyboard focus. Returns
    /// whether the board has to be revealed for it: held, but tucked. Letting go
    /// tucks nothing here: the poller's usual rules decide. A board it held no
    /// longer waits for the pointer to visit, or one the pointer never came to
    /// would stay down for good. Letting go of nothing (its window closes
    /// after losing the focus) changes nothing.
    /// </summary>
    public bool HoldForSettings(bool on)
    {
        if (SettingsHeld && !on)
        {
            StayOpen = false;
        }
        SettingsHeld = on;
        return on && !Shown;
    }

    public Rect? BoardOnScreen() => BoardRect is { } r ? OnScreen(r) : null;

    public Rect? TipOnScreen() => Tip is { } r ? OnScreen(r) : null;

    /// <summary>Whether the point (screen coordinates) is on the board or its tip: where the window takes clicks.</summary>
    public bool Hit(int x, int y) =>
        BoardOnScreen()?.Contains(x, y) == true || TipOnScreen()?.Contains(x, y) == true;

    /// <summary>Whether the point (screen coordinates) is on the way from the edge to the board, while that counts.</summary>
    public bool OnApproach(int x, int y) => Approach is { } r && OnScreen(r).Contains(x, y);

    /// <summary>Whether the point (screen coordinates) is on the strip the board came down from, while the way counts.</summary>
    public bool OnStrip(int x, int y) => Strip?.Contains(x, y) == true;

    Rect OnScreen(Rect r) => r with { X = WindowPos.X + r.X, Y = WindowPos.Y + r.Y };
}
