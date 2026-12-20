using System.Diagnostics;
using Tack.Core.Diagnostics;
using Tack.Windows.Sound;

namespace Tack.Board.Feedback;

/// <summary>
/// The tock of a pin going in and the pop of one coming out, as the XAML
/// board's: only when sound is on and the board is down, at the moment the
/// motions say the pin lands or leaves, over each other when several do. They
/// play on a mixer opened aside as the board comes down (it takes about a
/// tenth of a second) and let go of, aside too, once the board has
/// tucked or sound is turned off, so nothing plays and nothing of it is left
/// while tucked. A mixer that loses its output (headphones unplugged) is
/// replaced by one on the output there is then. A sound asked for while the
/// mixer opens plays when it is open, unless it would by then be
/// <see cref="Late"/>. The WAVs are embedded
/// in the board. UI thread only.
/// </summary>
sealed class Sounds(BoardContext board)
{
    /// <summary>How late a sound may still play: later, it would no longer go with what it sounds for.</summary>
    static readonly TimeSpan Late = TimeSpan.FromMilliseconds(100);

    WaveClip? _tock;
    WaveClip? _pop;
    bool _broken;
    SoundMixer? _mixer;
    bool _opening;

    /// <summary>Counts the stops: a mixer that opens after one is not wanted.</summary>
    int _wanted;
    WaveClip? _waiting;
    long _waitingSince;

    /// <summary>A pin goes into the cork: a muffled tock.</summary>
    public void Tock() => Play(ref _tock, "tock");

    /// <summary>A pin comes out of the cork: a small, dry tick.</summary>
    public void Pop() => Play(ref _pop, "pop");

    /// <summary>The board is coming down: the mixer opens now, if sound is on, so the first sound need not wait for it.</summary>
    public void Ready()
    {
        if (board.Look.Sound && !_broken && _mixer is null && !_opening)
        {
            _opening = true;
            var wanted = _wanted;
            Aside(() =>
            {
                var mixer = SoundMixer.Open(work => board.Ui.Post(work), Renew);
                if (!board.Ui.Post(() => Opened(mixer, wanted)))
                {
                    mixer?.Dispose();
                }
            });
        }
    }

    /// <summary>The board has tucked, or sound was turned off: whatever still plays stops, and the mixer goes.</summary>
    public void Stop()
    {
        _wanted++;
        _opening = false;
        _waiting = null;
        if (_mixer is { } mixer)
        {
            _mixer = null;
            Aside(mixer.Dispose);
        }
    }

    /// <summary>The mixer lost its output: a new one opens on whatever output there is now.</summary>
    void Renew()
    {
        if (_mixer is { Broken: true })
        {
            Stop();
            if (board.Revealed)
            {
                Ready();
            }
        }
    }

    void Opened(SoundMixer? mixer, int wanted)
    {
        if (wanted != _wanted)
        {
            if (mixer is not null)
            {
                Aside(mixer.Dispose);
            }
            return;
        }
        _opening = false;
        _mixer = mixer;
        if (_waiting is { } clip && Stopwatch.GetElapsedTime(_waitingSince) < Late)
        {
            mixer?.Play(clip);
        }
        _waiting = null;
    }

    void Play(ref WaveClip? clip, string name)
    {
        if (!board.Look.Sound || !board.Revealed || _broken)
        {
            return;
        }
        clip ??= Load(name);
        if (clip is null)
        {
            return;
        }
        if (_mixer is { } mixer)
        {
            if (mixer.Play(clip) || !mixer.Broken)
            {
                return;
            }
            Renew();
        }
        _waiting = clip;
        _waitingSince = Stopwatch.GetTimestamp();
        Ready();
    }

    /// <summary>
    /// Opening and disposing the mixer, on a thread of their own that ends with
    /// them: they block for tens of ms, and a pool thread would stay a while.
    /// </summary>
    static void Aside(Action work) => new Thread(work.Invoke) { IsBackground = true, Name = "tack-sound" }.Start();

    /// <summary>The sound's WAV, embedded in the board; null (and no more tries) if it is missing or unreadable.</summary>
    WaveClip? Load(string name)
    {
        using var stream = typeof(Sounds).Assembly.GetManifestResourceStream($"Tack.Board.Sounds.{name}.wav");
        var wave = new byte[stream?.Length ?? 0];
        stream?.ReadExactly(wave);
        var clip = WaveClip.Read(wave);
        if (clip is null)
        {
            DevTrace.Write($"sounds: the {name} sound is not in the board, or not a plain WAV");
            _broken = true;
        }
        return clip;
    }
}
