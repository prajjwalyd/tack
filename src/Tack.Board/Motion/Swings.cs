using System.Diagnostics;
using Tack.Board.Prints;
using Tack.Core.Pinboard.Motion;

namespace Tack.Board.Motion;

/// <summary>
/// Prints swinging on their pins, on their swing layers, as the XAML board's:
/// a nudge adds to a swing already going, so nudges blend. Swings are fired
/// on the compositor, and their ends are never heard. No swings under
/// reduced motion, on a leaving print or while tucked. UI thread only.
/// </summary>
sealed class Swings(BoardContext board)
{
    readonly Dictionary<PrintItem, (Swing Swing, long Start, Playing Playing)> _going = [];

    /// <summary>Pushes <paramref name="item"/> to peak at about <paramref name="amplitude"/> degrees.</summary>
    public void Nudge(PrintItem item, double amplitude)
    {
        if (board.Reduced || item.Leaving || !board.Revealed || item.View is not { } view || board.Keyframer is not { } keyframer)
        {
            return;
        }
        var now = Stopwatch.GetTimestamp();
        Swing? current = null;
        double elapsed = 0;
        if (_going.TryGetValue(item, out var going) && !going.Playing.Over)
        {
            (current, elapsed) = (going.Swing, Stopwatch.GetElapsedTime(going.Start, now).TotalMilliseconds);
        }
        var swing = Swing.Nudge(amplitude, board.Clock.Scale, current, elapsed);
        // Fired, not heard: a swing dying away never wakes Tack, and is over by the clock.
        _going[item] = (swing, now, keyframer.Fire(swing.Timeline().Sample(), view.Hang.Swing, 0));
        foreach (var over in _going.Where(pair => pair.Value.Playing.Over).Select(pair => pair.Key).ToArray())
        {
            _going.Remove(over);
        }
    }

    /// <summary>Stops <paramref name="item"/>'s swing where it is (it is leaving, and its fall takes over).</summary>
    public void Stop(PrintItem item)
    {
        if (_going.Remove(item, out var going))
        {
            going.Playing.Cancel();
        }
    }

    /// <summary>Every swing stops, hanging straight again: the board has tucked, or less motion is asked for.</summary>
    public void Clear()
    {
        foreach (var (item, going) in _going)
        {
            going.Playing.Cancel();
            if (item.View is { } view)
            {
                board.Keyframer?.Set(view.Hang.Swing, Channel.Rotation, 0);
            }
        }
        _going.Clear();
    }
}
