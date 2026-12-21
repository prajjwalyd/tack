using System.Collections.Concurrent;
using System.Diagnostics;
using Tack.Core.Threading;

namespace Tack.Board.Harness;

/// <summary>
/// How long the UI thread takes to answer, asked once a filmed frame: work
/// posted to it with the frame's number, timed from the post until it runs.
/// A frame whose answer is slow shows the UI thread busy, or stalled, then.
/// </summary>
sealed class UiProbe(IUiQueue ui)
{
    readonly ConcurrentDictionary<int, double> _waits = new();

    /// <summary>Asks the UI thread to answer for frame <paramref name="frame"/>. Any thread.</summary>
    public void Ask(int frame)
    {
        var posted = Stopwatch.GetTimestamp();
        ui.Post(() => _waits[frame] = Stopwatch.GetElapsedTime(posted).TotalMilliseconds);
    }

    /// <summary>How long frame <paramref name="frame"/>'s answer took, ms; -1 if it has not come.</summary>
    public double Wait(int frame) => _waits.TryGetValue(frame, out var ms) ? ms : -1;
}
