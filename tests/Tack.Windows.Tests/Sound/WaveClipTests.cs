using System.Buffers.Binary;
using Tack.Windows.Sound;

namespace Tack.Windows.Tests.Sound;

public sealed class WaveClipTests
{
    [Fact]
    public void A_plain_wav_gives_its_format_and_samples()
    {
        var clip = WaveClip.Read(Waves.Silence(100));
        Assert.NotNull(clip);
        Assert.Equal(1, clip.Format.wFormatTag);
        Assert.Equal(1, clip.Format.nChannels);
        Assert.Equal(44100u, clip.Format.nSamplesPerSec);
        Assert.Equal(16, clip.Format.wBitsPerSample);
        Assert.Equal(8820u, clip.Length);
        Assert.Equal(100, clip.Duration.TotalMilliseconds, 3);
    }

    [Fact]
    public void Other_chunks_are_passed_over_odd_sizes_and_all()
    {
        var wave = Waves.Make(Waves.Chunk("LIST", new byte[5]), Waves.Fmt(3, 2, 48000, 32), Waves.Chunk("cue ", new byte[3]),
            Waves.Chunk("data", new byte[64]));
        var clip = WaveClip.Read(wave);
        Assert.NotNull(clip);
        Assert.Equal(3, clip.Format.wFormatTag);
        Assert.Equal(64u, clip.Length);
    }

    [Fact]
    public void A_part_frame_at_the_end_is_left_out()
    {
        var clip = WaveClip.Read(Waves.Make(Waves.Fmt(1, 2, 44100, 16), Waves.Chunk("data", new byte[10])));
        Assert.NotNull(clip);
        Assert.Equal(8u, clip.Length);
    }

    [Fact]
    public void What_is_not_a_plain_wav_is_none()
    {
        Assert.Null(WaveClip.Read([]));
        Assert.Null(WaveClip.Read("RIFF\0\0\0\0AVI "u8));
        Assert.Null(WaveClip.Read(Waves.Make(Waves.Fmt(2, 1, 44100, 4), Waves.Chunk("data", new byte[64]))));
        Assert.Null(WaveClip.Read(Waves.Make(Waves.Chunk("data", new byte[64]), Waves.Fmt(1, 1, 44100, 16))));
        Assert.Null(WaveClip.Read(Waves.Make(Waves.Fmt(1, 1, 44100, 16), Waves.Chunk("data", []))));
        Assert.Null(WaveClip.Read(Waves.Make(Waves.Fmt(1, 1, 44100, 16))));
    }

    [Fact]
    public void A_chunk_longer_than_the_file_is_none()
    {
        var wave = Waves.Make(Waves.Fmt(1, 1, 44100, 16), Waves.Chunk("data", new byte[64]));
        BinaryPrimitives.WriteInt32LittleEndian(wave.AsSpan(wave.Length - 68), int.MaxValue);
        Assert.Null(WaveClip.Read(wave));
    }
}
