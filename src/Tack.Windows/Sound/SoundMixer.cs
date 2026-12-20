using System.Diagnostics;
using System.Runtime.InteropServices;
using Tack.Core.Diagnostics;
using Windows.Win32;
using Windows.Win32.Media.Audio;
using Windows.Win32.Media.Audio.XAudio2;

namespace Tack.Windows.Sound;

/// <summary>
/// Short sounds played the moment they are asked for, several at once, as
/// Windows' PlaySound could not (it plays one, cuts it off for the next, and
/// falls far behind when asked often): XAudio2's mixer on the default output,
/// which it follows when the default changes. Each sound plays on a voice of
/// its own, at most <see cref="MaxPlaying"/>; the same clip asked for twice
/// within <see cref="Together"/> plays once, since two started on the same
/// sample would only be one sound twice as loud. Opening takes about a tenth
/// of a second, and the engine has a thread of its own and keeps the output
/// awake, so it is opened off the UI thread, only while it is wanted, and
/// disposed after. XAudio2_8.dll, as CsWin32 names it, hands over to
/// XAudio2_9.dll on Windows 10 and later. One thread at a time.
/// </summary>
public sealed unsafe class SoundMixer : IDisposable
{
    /// <summary>At most this many sounds at once; one more is dropped.</summary>
    public const int MaxPlaying = 6;

    /// <summary>The mixer's pass: a clip started twice within it starts on the same sample.</summary>
    public static readonly TimeSpan Together = TimeSpan.FromMilliseconds(10);

    readonly IXAudio2* _engine;
    readonly IXAudio2MasteringVoice* _output;
    readonly IXAudio2SourceVoice*[] _voices = new IXAudio2SourceVoice*[MaxPlaying];
    readonly WaveClip[] _clips = new WaveClip[MaxPlaying];
    readonly long[] _started = new long[MaxPlaying];
    int _count;
    bool _disposed;

    SoundMixer(IXAudio2* engine, IXAudio2MasteringVoice* output)
    {
        _engine = engine;
        _output = output;
    }

    /// <summary>A mixer on the default output; null if there is none, or XAudio2 failed. Takes about a tenth of a second.</summary>
    public static SoundMixer? Open()
    {
        IXAudio2* engine = null;
        try
        {
            PInvoke.XAudio2CreateWithVersionInfo(&engine, 0, PInvoke.XAUDIO2_DEFAULT_PROCESSOR, PInvoke.NTDDI_WIN10_CO).ThrowOnFailure();
            IXAudio2MasteringVoice* output = null;
            engine->CreateMasteringVoice(&output, 0, 0, 0, default, null, AUDIO_STREAM_CATEGORY.AudioCategory_SoundEffects);
            return new SoundMixer(engine, output);
        }
        catch (COMException e)
        {
            DevTrace.Write($"sound: no mixer: {e.Message}");
            if (engine is not null)
            {
                engine->Release();
            }
            return null;
        }
    }

    /// <summary>Starts <paramref name="clip"/> now, over whatever still plays. False if it did not start: every voice is busy, or it just did.</summary>
    public bool Play(WaveClip clip)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        try
        {
            var at = Free(clip);
            if (at < 0)
            {
                return false;
            }
            var buffer = new XAUDIO2_BUFFER { Flags = PInvoke.XAUDIO2_END_OF_STREAM, AudioBytes = clip.Length, pAudioData = clip.Samples };
            _voices[at]->SubmitSourceBuffer(&buffer, null);
            _voices[at]->Start(0, 0);
            _clips[at] = clip;
            _started[at] = Stopwatch.GetTimestamp();
            return true;
        }
        catch (COMException e)
        {
            DevTrace.Write($"sound: not played: {e.Message}");
            return false;
        }
    }

    /// <summary>Everything still playing stops, and the engine, its thread and its hold on the output go. Can take a few tens of ms.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        for (var i = 0; i < _count; i++)
        {
            _voices[i]->DestroyVoice();
        }
        _output->DestroyVoice();
        _engine->Release();
    }

    /// <summary>
    /// The voice to play <paramref name="clip"/> on: one of its format with
    /// nothing left to play, else a new one; -1 if all are busy or the clip
    /// started just now.
    /// </summary>
    int Free(WaveClip clip)
    {
        var free = -1;
        for (var i = 0; i < _count; i++)
        {
            XAUDIO2_VOICE_STATE state;
            _voices[i]->GetState(&state, PInvoke.XAUDIO2_VOICE_NOSAMPLESPLAYED);
            if (state.BuffersQueued > 0)
            {
                if (_clips[i] == clip && Stopwatch.GetElapsedTime(_started[i]) < Together)
                {
                    return -1;
                }
            }
            else if (free < 0 && Same(_clips[i].Format, clip.Format))
            {
                free = i;
            }
        }
        if (free >= 0 || _count == MaxPlaying)
        {
            return free;
        }
        var format = clip.Format;
        IXAudio2SourceVoice* voice = null;
        _engine->CreateSourceVoice(&voice, &format, 0, 1f, null, null, null);
        _voices[_count] = voice;
        _clips[_count] = clip;
        return _count++;
    }

    static bool Same(in WAVEFORMATEX a, in WAVEFORMATEX b) =>
        MemoryMarshal.AsBytes(new ReadOnlySpan<WAVEFORMATEX>(in a)).SequenceEqual(MemoryMarshal.AsBytes(new ReadOnlySpan<WAVEFORMATEX>(in b)));
}
