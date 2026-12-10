using Tack.Core.Pinboard.Motion;
using Tack.Core.Threading;

namespace Tack.Board.Feedback;

/// <summary>
/// What screen readers are told when something happens without the focus
/// moving ("Pinned", "Unpinned", "Copied", "Kept", "No longer kept" and every
/// notice), timed as the XAML board's announcer: a burst settles on its last
/// words, the same words twice are said twice, the status line keeps them a
/// few seconds, and while the board is tucked the latest is held and said at
/// the next reveal if still fresh. <see cref="Spoken"/> is what the board's
/// tree raises its notification from, and <see cref="Line"/> what its status
/// line holds. UI thread only.
/// </summary>
sealed class Announcer(BoardContext board)
{
    /// <summary>Lets a burst settle on its last words. Class C.</summary>
    const double SayMs = 40;

    /// <summary>A screen reader needs this long to read it out. Class C.</summary>
    const double KeepMs = 4000;

    /// <summary>Words held while tucked go unsaid after this. Class C.</summary>
    const double StaleMs = 2000;

    IUiTimer? _timer;
    (string Text, long At)? _held;
    string _line = string.Empty;

    /// <summary>Words to say now, politely, as a notification that replaces any still being said.</summary>
    public event Action<string>? Spoken;

    /// <summary>The status line's words: the last said, for a few seconds; empty otherwise.</summary>
    public string Line
    {
        get => _line;
        private set
        {
            var was = _line;
            _line = value;
            if (was != value)
            {
                LineChanged?.Invoke(was, value);
            }
        }
    }

    /// <summary>The status line's words changed (from, to), as a XAML TextBlock's name changed with its text.</summary>
    public event Action<string, string>? LineChanged;

    /// <summary>Says <paramref name="text"/> 40 ms from now; while tucked, at the next reveal.</summary>
    public void Say(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }
        if (!board.Revealed)
        {
            _held = (text, Environment.TickCount64);
            return;
        }
        board.Timers.Cancel(_timer);
        Line = string.Empty;
        _timer = board.Timers.Later(MotionClock.Fixed(SayMs, "a burst of words settles on the last"), () => Speak(text));
    }

    /// <summary>The board came down: words held while it was tucked are said, if still fresh.</summary>
    public void Revealed()
    {
        if (_held is { } held)
        {
            _held = null;
            if (Environment.TickCount64 - held.At <= MotionClock.Fixed(StaleMs, "how old held words may be is staleness"))
            {
                Say(held.Text);
            }
        }
    }

    /// <summary>The board tucks: nothing more is said, and the line is cleared.</summary>
    public void Tucking()
    {
        board.Timers.Cancel(_timer);
        _timer = null;
        _held = null;
        Line = string.Empty;
    }

    void Speak(string text)
    {
        Line = text;
        Spoken?.Invoke(text);
        _timer = board.Timers.Later(MotionClock.Fixed(KeepMs, "a screen reader needs the time to read it out"), () =>
        {
            _timer = null;
            Line = string.Empty;
        });
    }
}
