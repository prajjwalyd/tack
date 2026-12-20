using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Windows.Win32.Media.Audio;

namespace Tack.Windows.Sound;

/// <summary>
/// A short sound read from a WAV file: its format and its samples, copied
/// once to memory that lives as long as the process, since the mixer reads
/// them while it plays, after the call that started it has returned. Plain
/// PCM or float samples only.
/// </summary>
public sealed unsafe class WaveClip
{
    const ushort Pcm = 1;
    const ushort Float = 3;

    WaveClip(WAVEFORMATEX format, ReadOnlySpan<byte> samples)
    {
        Format = format;
        Length = (uint)samples.Length;
        Samples = (byte*)NativeMemory.Alloc((nuint)samples.Length);
        samples.CopyTo(new Span<byte>(Samples, samples.Length));
    }

    internal WAVEFORMATEX Format { get; }

    internal byte* Samples { get; }

    /// <summary>The samples' size in bytes.</summary>
    internal uint Length { get; }

    /// <summary>How long it plays.</summary>
    public TimeSpan Duration => TimeSpan.FromSeconds((double)Length / Format.nAvgBytesPerSec);

    /// <summary>The clip in a whole RIFF WAV file; null if it is not one, or not plain PCM or float.</summary>
    public static WaveClip? Read(ReadOnlySpan<byte> wave)
    {
        if (wave.Length < 12 || !wave[..4].SequenceEqual("RIFF"u8) || !wave[8..12].SequenceEqual("WAVE"u8))
        {
            return null;
        }
        WAVEFORMATEX? format = null;
        for (var at = 12; at + 8 <= wave.Length;)
        {
            var id = wave.Slice(at, 4);
            var size = BinaryPrimitives.ReadInt32LittleEndian(wave[(at + 4)..]);
            var body = at + 8;
            if (size < 0 || size > wave.Length - body)
            {
                return null;
            }
            if (id.SequenceEqual("fmt "u8))
            {
                format = ReadFormat(wave.Slice(body, size));
            }
            else if (id.SequenceEqual("data"u8))
            {
                if (format is not { } known)
                {
                    return null;
                }
                // Whole frames only: the mixer takes nothing else.
                var whole = size - size % known.nBlockAlign;
                return whole > 0 ? new WaveClip(known, wave.Slice(body, whole)) : null;
            }
            at = body + size + (size & 1);
        }
        return null;
    }

    /// <summary>The fmt chunk's first 16 bytes, if they describe PCM or float samples.</summary>
    static WAVEFORMATEX? ReadFormat(ReadOnlySpan<byte> chunk)
    {
        if (chunk.Length < 16)
        {
            return null;
        }
        var format = new WAVEFORMATEX
        {
            wFormatTag = BinaryPrimitives.ReadUInt16LittleEndian(chunk),
            nChannels = BinaryPrimitives.ReadUInt16LittleEndian(chunk[2..]),
            nSamplesPerSec = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]),
            nAvgBytesPerSec = BinaryPrimitives.ReadUInt32LittleEndian(chunk[8..]),
            nBlockAlign = BinaryPrimitives.ReadUInt16LittleEndian(chunk[12..]),
            wBitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(chunk[14..]),
        };
        var plain = format.wFormatTag is Pcm or Float && format.nChannels > 0 && format.nBlockAlign > 0 && format.nAvgBytesPerSec > 0;
        return plain ? format : null;
    }
}
