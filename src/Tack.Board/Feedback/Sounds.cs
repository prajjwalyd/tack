using Tack.Core.Diagnostics;
using Tack.Windows.Sound;

namespace Tack.Board.Feedback;

/// <summary>
/// The tock of a pin going in and the pop of one coming out, as the XAML
/// board's: only when sound is on and the board is down, at the moment the
/// motions say the pin lands or leaves. A sound still playing is stopped once
/// the board has tucked or sound is turned off, so nothing plays while
/// tucked. The WAVs are embedded in the board. UI thread only.
/// </summary>
sealed class Sounds(BoardContext board)
{
    MemorySound? _tock;
    MemorySound? _pop;
    bool _broken;
    bool _played;

    /// <summary>A pin goes into the cork: a muffled tock.</summary>
    public void Tock() => Play(ref _tock, "tock");

    /// <summary>A pin comes out of the cork: a small, dry tick.</summary>
    public void Pop() => Play(ref _pop, "pop");

    /// <summary>The board has tucked, or sound was turned off: whatever still plays stops.</summary>
    public void Stop()
    {
        if (_played)
        {
            MemorySound.Stop();
            _played = false;
        }
    }

    void Play(ref MemorySound? sound, string name)
    {
        if (!board.Look.Sound || !board.Revealed || _broken)
        {
            return;
        }
        sound ??= Load(name);
        _played |= sound?.Play() == true;
    }

    /// <summary>The sound's WAV, embedded in the board; null (and no more tries) if it is missing.</summary>
    MemorySound? Load(string name)
    {
        using var stream = typeof(Sounds).Assembly.GetManifestResourceStream($"Tack.Board.Sounds.{name}.wav");
        if (stream is null)
        {
            DevTrace.Write($"sounds: the {name} sound is not in the board");
            _broken = true;
            return null;
        }
        var wave = new byte[stream.Length];
        stream.ReadExactly(wave);
        return new MemorySound(wave);
    }
}
