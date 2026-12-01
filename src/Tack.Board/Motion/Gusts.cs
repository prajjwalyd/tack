using System.Diagnostics;
using Tack.Board.Prints;
using Tack.Core.Pinboard.Motion;
using Tack.Core.Threading;

namespace Tack.Board.Motion;

/// <summary>
/// The breeze, as the XAML board's: every 12 to 25 seconds while the board
/// is down and the pointer is on it, a faint push ripples along the prints in
/// view (<see cref="Breeze"/>). The XAML board's blew whether or not the
/// pointer was there; a breeze on the compositor still wakes Tack a few dozen
/// times, so a board left down untouched (the shortcut, a peek) stays still.
/// Not under reduced motion, nor while a print is pressed or dragged out; the
/// hovered print and prints waiting to pin on are left alone. Unlike the
/// XAML board's, the breezes are planned ahead, <see cref="HangLayers.GustLayers"/>
/// at a time, and fired on the compositor with their delays, each on a gust
/// layer of its own: the board is never woken for a breeze, only once after
/// the last planned one to plan the next. A print hovered or pressed has its
/// pushes not yet started taken back. UI thread only.
/// </summary>
sealed class Gusts(BoardContext board)
{
    readonly List<(PrintItem Item, Playing Playing, long StartsAt)> _planned = [];
    IUiTimer? _next;

    /// <summary>
    /// Follows the pointer's hover: a print hovered is spared, the breeze
    /// blows while the pointer is on the board, and waits while a press is held.
    /// </summary>
    public void Follow(Input.HoverLook hover)
    {
        hover.Hovering += Spare;
        hover.Over += over => Toggle(over);
        hover.HoldingChanged += holding => Toggle(!holding);
    }

    void Toggle(bool on)
    {
        if (on)
        {
            Start();
        }
        else
        {
            Stop();
        }
    }

    /// <summary>Plans the next breezes from now, if the board is down and full motion is wanted; any earlier plan not yet blown is dropped.</summary>
    public void Start()
    {
        Stop();
        if (!board.Revealed || board.Reduced || board.Input.Pointer.Hover.Pointer is null || board.Keyframer is not { } keyframer)
        {
            return;
        }
        var live = InView();
        var now = Stopwatch.GetTimestamp();
        var at = 0.0;
        var end = 0.0;
        for (var layer = 0; layer < HangLayers.GustLayers; layer++)
        {
            at += Breeze.NextMs(board.Random.NextDouble);
            foreach (var push in Breeze.Plan(live.Count, board.Clock, board.Random.NextDouble))
            {
                var (item, view) = live[push.Index];
                var swing = Swing.Nudge(push.Amplitude, board.Clock.Scale);
                var delay = at + push.DelayMs;
                var playing = keyframer.Fire(swing.Timeline().Sample(), view.Hang.Gusts[layer], delay);
                _planned.Add((item, playing, now + (long)(delay * Stopwatch.Frequency / 1000)));
                end = Math.Max(end, delay + swing.WallMs);
            }
        }
        // Once the last planned breeze has died away, the next ones are planned: one wake-up for every few breezes.
        _next = board.Timers.Later(Math.Max(end, at), () =>
        {
            _next = null;
            Start();
        });
    }

    /// <summary>No more breezes: pushes not yet started are taken back, and any under way die away.</summary>
    public void Stop()
    {
        board.Timers.Cancel(_next);
        _next = null;
        Take(_ => true);
        _planned.Clear();
    }

    /// <summary><paramref name="item"/> is hovered, pressed or leaving: its pushes not yet started are taken back.</summary>
    public void Spare(PrintItem item) => Take(planned => planned == item);

    /// <summary>The prints in view that a breeze moves, in row order.</summary>
    List<(PrintItem, PrintVisual)> InView()
    {
        var hovered = board.Input.Sight.Hovered;
        var live = new List<(PrintItem, PrintVisual)>();
        foreach (var item in board.Row.Near(0))
        {
            if (item.View is { } view && !item.Leaving && !item.Hidden && item != hovered)
            {
                live.Add((item, view));
            }
        }
        return live;
    }

    void Take(Func<PrintItem, bool> which)
    {
        var now = Stopwatch.GetTimestamp();
        for (var i = _planned.Count - 1; i >= 0; i--)
        {
            var (item, playing, startsAt) = _planned[i];
            if (playing.Over || !which(item))
            {
                if (playing.Over)
                {
                    _planned.RemoveAt(i);
                }
                continue;
            }
            // One already swinging is left to die away, as a breeze under way always was.
            if (startsAt > now)
            {
                playing.Cancel();
            }
            _planned.RemoveAt(i);
        }
    }
}
