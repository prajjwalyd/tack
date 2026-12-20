using System.Buffers.Binary;

namespace Tack.Windows.Tests.Sound;

/// <summary>Small RIFF WAV files made in memory: silence, or whatever chunks a test needs.</summary>
static class Waves
{
    /// <summary>A WAV of <paramref name="ms"/> of silence: mono 16-bit at 44.1 kHz, as the board's.</summary>
    public static byte[] Silence(int ms) => Make(Fmt(1, 1, 44100, 16), Chunk("data", new byte[44100 * 2 * ms / 1000]));

    /// <summary>A RIFF WAVE file of these chunks, in order.</summary>
    public static byte[] Make(params byte[][] chunks)
    {
        var body = chunks.SelectMany(c => c).ToArray();
        var file = new byte[12 + body.Length];
        "RIFF"u8.CopyTo(file);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(4), 4 + body.Length);
        "WAVE"u8.CopyTo(file.AsSpan(8));
        body.CopyTo(file, 12);
        return file;
    }

    /// <summary>A fmt chunk: the format tag (1 PCM, 3 float, 2 ADPCM), channels, rate and bits.</summary>
    public static byte[] Fmt(ushort tag, ushort channels, int rate, ushort bits)
    {
        var body = new byte[16];
        var align = (ushort)(channels * bits / 8);
        BinaryPrimitives.WriteUInt16LittleEndian(body, tag);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(2), channels);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), rate);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(8), rate * align);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(12), align);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(14), bits);
        return Chunk("fmt ", body);
    }

    /// <summary>A chunk, padded to an even size as RIFF has it.</summary>
    public static byte[] Chunk(string id, byte[] body)
    {
        var chunk = new byte[8 + body.Length + (body.Length & 1)];
        System.Text.Encoding.ASCII.GetBytes(id).CopyTo(chunk, 0);
        BinaryPrimitives.WriteInt32LittleEndian(chunk.AsSpan(4), body.Length);
        body.CopyTo(chunk, 8);
        return chunk;
    }
}
