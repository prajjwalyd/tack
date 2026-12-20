using System.Collections.Concurrent;
using Tack.Windows.Sound;
using Windows.Win32.Foundation;

namespace Tack.Windows.Tests.Sound;

// Real XAudio2 on the default output, playing silence only; skipped on a
// machine with no output. What the mixer posts runs when a test drains it.
public sealed unsafe class SoundMixerTests
{
    /// <summary>XAUDIO2_E_DEVICE_INVALIDATED: the output went.</summary>
    const int OutputLost = unchecked((int)0x88960004);

    readonly ConcurrentQueue<Action> _posted = new();
    int _lost;

    [Fact]
    public void Sounds_overlap_up_to_the_most_and_one_more_is_dropped()
    {
        using var mixer = Open();
        var clips = Enumerable.Range(0, SoundMixer.MaxPlaying + 1).Select(_ => Clip(1000)).ToArray();
        Assert.All(clips[..SoundMixer.MaxPlaying], clip => Assert.True(mixer.Play(clip)));
        Assert.False(mixer.Play(clips[^1]));
    }

    [Fact]
    public void The_same_clip_asked_for_twice_at_once_plays_once()
    {
        using var mixer = Open();
        var clip = Clip(1000);
        Assert.True(mixer.Play(clip));
        Assert.False(mixer.Play(clip));
        Assert.True(mixer.Play(Clip(1000)));
    }

    [Fact]
    public void A_voice_plays_again_once_its_clip_has_ended()
    {
        using var mixer = Open();
        var clips = Enumerable.Range(0, SoundMixer.MaxPlaying).Select(_ => Clip(20)).ToArray();
        Assert.All(clips, clip => Assert.True(mixer.Play(clip)));
        Thread.Sleep(500);
        Assert.All(clips, clip => Assert.True(mixer.Play(clip)));
    }

    [Fact]
    public void Disposed_it_plays_nothing_and_a_second_dispose_is_fine()
    {
        var mixer = Open();
        mixer.Play(Clip(1000));
        mixer.Dispose();
        mixer.Dispose();
        Assert.Throws<ObjectDisposedException>(() => mixer.Play(Clip(20)));
    }

    [Fact]
    public void The_engine_stops_once_nothing_has_played_for_a_moment_and_starts_for_the_next_sound()
    {
        using var mixer = Open();
        Settle();
        Assert.False(mixer.Running);
        Assert.True(mixer.Play(Clip(1000)));
        Assert.True(mixer.Running);
        Settle();
        Assert.True(mixer.Running);
        Assert.True(mixer.Play(Clip(20)));
        Thread.Sleep(1000);
        Settle();
        Assert.False(mixer.Running);
    }

    [Fact]
    public void A_lost_output_leaves_it_broken_and_says_so_once()
    {
        using var mixer = Open();
        Assert.True(mixer.Play(Clip(20)));
        mixer.Hooks.Engine->OnCriticalError(new HRESULT(OutputLost));
        mixer.Hooks.Engine->OnCriticalError(new HRESULT(OutputLost));
        Drain();
        Assert.True(mixer.Broken);
        Assert.Equal(1, _lost);
        Assert.False(mixer.Play(Clip(20)));
    }

    /// <summary>Waits past the quiet passes, then runs what was posted.</summary>
    void Settle()
    {
        Thread.Sleep(400);
        Drain();
    }

    void Drain()
    {
        while (_posted.TryDequeue(out var work))
        {
            work();
        }
    }

    SoundMixer Open()
    {
        var mixer = SoundMixer.Open(_posted.Enqueue, () => _lost++);
        Assert.SkipWhen(mixer is null, "This machine has no sound output.");
        return mixer;
    }

    static WaveClip Clip(int ms) => WaveClip.Read(Waves.Silence(ms))!;
}
