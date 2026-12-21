using System.Diagnostics;
using System.Globalization;
using Tack.Core.Pinboard.Life;
using Windows.UI.Composition;

namespace Tack.Board;

/// <summary>
/// Times each reveal from the call: when its work on the UI thread is done
/// ("sync"), when the compositor has committed it ("commit": the slide has
/// started), and when the prints' commit lands. A reveal is "first" (the
/// first in the process), "cold" (after a release) or "warm" (in grace).
/// For measuring; it costs a timestamp per reveal.
/// </summary>
sealed class RevealTimer
{
    long _started;
    string _kind = "first";
    int _reveals;

    /// <summary>One measurement, as "name kind=... ms=..."; on the UI thread.</summary>
    public event Action<string>? Measured;

    /// <summary>A reveal starts with the board <paramref name="before"/>.</summary>
    public void Start(LifeState before)
    {
        _started = Stopwatch.GetTimestamp();
        _kind = before == LifeState.Cold ? (_reveals == 0 ? "first" : "cold") : "warm";
        _reveals++;
    }

    /// <summary>Says how long since the reveal started, now.</summary>
    public void Mark(string what) => Measured?.Invoke(Line(what, _kind, Stopwatch.GetElapsedTime(_started)));

    /// <summary>Says how long since the reveal started once <paramref name="compositor"/> has committed what was just done.</summary>
    public void Commit(Compositor compositor, string what)
    {
        var (started, kind) = (_started, _kind);
        compositor.RequestCommitAsync().Completed = (_, _) => Measured?.Invoke(Line(what, kind, Stopwatch.GetElapsedTime(started)));
    }

    static string Line(string what, string kind, TimeSpan elapsed) =>
        string.Create(CultureInfo.InvariantCulture, $"{what} kind={kind} ms={elapsed.TotalMilliseconds:F1}");
}
