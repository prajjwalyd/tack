namespace Tack.Core.Reveal;

/// <summary>
/// When a board that is down goes back up. Nothing polls for it: it is asked
/// at a look Windows prompts (the board says the pointer reached it or left
/// it, another window comes to the front, the shell says a full-screen app
/// opened or closed, something that held the board lets go) and at
/// the time it named last. Pure, over the view, so the rules are tested
/// without a pointer. Times are on the monotonic clock.
/// <list type="bullet">
/// <item>A click elsewhere that brings another window to the front tucks at
/// once, as does a full-screen app (<see cref="FullScreenTucks"/>), unless a
/// print is being dragged out, its menu is open or a press on the board holds
/// the pointer.</item>
/// <item>The pointer on the board (its region: the board, its lift margin, the
/// tip, the notice while it offers Undo), and not on another window over it,
/// keeps it down, and so does the pointer on its way from the edge until it
/// reaches the board (<see cref="EdgeApproach"/>) or on the strip it came
/// from, a drag out, the menu, a press on the board, Settings holding it, the
/// notice offering Undo after a clear, or a reveal by the shortcut or the tray
/// that neither the pointer has visited nor Settings has held and let go.</item>
/// <item>A peek, for a new print or those Undo brings back, keeps it down until
/// the peek ends, unless the pointer has been on the board since.</item>
/// <item>Otherwise it goes up the leave delay after the last of those ended,
/// or after a press on the taskbar did: on the tray icon, it toggles the board
/// as the button comes up, and one gone up under it would come straight back.</item>
/// </list>
/// </summary>
public sealed class ShownWatch
{
    /// <summary>Since when nothing has kept the board down; null while something does.</summary>
    TimeSpan? _away;

    /// <summary>When a look last found the pointer on the strip above the board's window, which cannot say when it leaves; null since one did not.</summary>
    TimeSpan? _onStrip;

    /// <summary>
    /// A full-screen app in front on the board's monitor (<see cref="View.Fullscreen"/>;
    /// one on another monitor leaves it be) sends the board back up: the edge's and a new
    /// capture's board, though Snipping Tool's overlay only the edge's, since a
    /// new capture's board may well come down while that overlay is still
    /// fading out. A full-screen app also wins over the Settings hold, whoever
    /// revealed the board (but not Snipping Tool's own overlay).
    /// </summary>
    public static bool FullScreenTucks(View view)
    {
        if (!view.Fullscreen)
        {
            return false;
        }
        var byReason = view.Reason switch
        {
            RevealReason.Edge => true,
            RevealReason.New => !view.Snipping,
            _ => false,
        };
        return byReason || (view.SettingsHeld && !view.Snipping);
    }

    /// <summary>
    /// One look at a board that is down: when it goes up unless something
    /// changes first, which is also when to look again, or null to wait until
    /// something does. A time not after <paramref name="now"/> means now.
    /// <paramref name="pointer"/>: where the pointer is (screen px), null when
    /// it cannot be read. <paramref name="clicked"/>: a mouse button brought
    /// another window to the front, off the taskbar. <paramref name="covered"/>:
    /// the window under the pointer is not one of the app's, so the pointer is
    /// on neither the board nor its way there, whatever the coordinates say (a
    /// window over the board, or the board's window not shown yet), as the
    /// board's window, which says when the pointer leaves it, would have it.
    /// <paramref name="pressingTaskbar"/>: a mouse button is held on the
    /// taskbar, and nothing says when it comes up, so it is looked at again.
    /// Marks the board visited, and the way from the edge gone, when the
    /// pointer is on the board.
    /// </summary>
    public TimeSpan? TuckAt(View view, TimeSpan now, (int X, int Y)? pointer, bool clicked, TimeSpan leaveDelay, bool covered = false, bool pressingTaskbar = false)
    {
        var seen = covered ? null : pointer;
        var onBoard = seen is { } p && view.Hit(p.X, p.Y);
        // Fresh from the edge, still on the way to the board, or on the strip it came from.
        var onTheWay = !onBoard && (seen is { } q && view.OnApproach(q.X, q.Y) || pointer is { } e && view.OnStrip(e.X, e.Y));
        var held = view.Dragging != null || view.MenuOpen || view.Pressing;
        // Not in Settings, which counts as outside the board but is what holds it down.
        var clickedOutside = clicked && !onBoard && !view.SettingsHeld;
        if (!held && (clickedOutside || FullScreenTucks(view)))
        {
            return now;
        }
        if (onBoard)
        {
            view.Visit();
        }
        var kept = held || view.StayOpen || view.SettingsHeld || view.UndoOffered;
        if (onBoard || onTheWay || kept)
        {
            _away = null;
            // On the strip above the board's window, which cannot say when the pointer leaves it: looked at again.
            _onStrip = covered && !kept ? now : null;
            return _onStrip + leaveDelay;
        }
        if (pressingTaskbar)
        {
            Forget();
            return now + leaveDelay;
        }
        var leftStrip = LeftStripSince(view, now, pointer, leaveDelay);
        _onStrip = null;
        if (!view.Entered && view.PeekUntil is { } until && now < until)
        {
            _away = until;
        }
        else if (_away is not { } since || since > now)
        {
            // Nothing held it a moment ago, or a peek that no longer counts did.
            _away = leftStrip ?? now;
        }
        return _away + leaveDelay;
    }

    /// <summary>The board went up: the next reveal starts afresh.</summary>
    public void Forget() => (_away, _onStrip) = (null, null);

    /// <summary>
    /// When the pointer, found gone at the look a look on the strip named, was
    /// last seen there: it left some time since, unheard, so the leave delay
    /// runs from then, or the board would stay down up to twice as long. Null
    /// at a look before that, which something heard woke (the board saying the
    /// pointer left its way, perhaps), and where the board's window takes the
    /// pointer, which covered there may not be shown yet: from now, then.
    /// </summary>
    TimeSpan? LeftStripSince(View view, TimeSpan now, (int X, int Y)? pointer, TimeSpan leaveDelay)
    {
        var inWindow = pointer is { } p && (view.Hit(p.X, p.Y) || view.OnApproach(p.X, p.Y));
        return _onStrip is { } seen && now >= seen + leaveDelay && !inWindow ? seen : null;
    }
}
