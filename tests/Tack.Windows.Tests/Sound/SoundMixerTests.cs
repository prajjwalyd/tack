using Tack.Windows.Sound;

namespace Tack.Windows.Tests.Sound;

// Real XAudio2 on the default output, playing silence only; skipped on a
// machine with no output.
public sealed class SoundMixerTests
{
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

    static SoundMixer Open()
    {
        var mixer = SoundMixer.Open();
        Assert.SkipWhen(mixer is null, "This machine has no sound output.");
        return mixer;
    }

    static WaveClip Clip(int ms) => WaveClip.Read(Waves.Silence(ms))!;
}
