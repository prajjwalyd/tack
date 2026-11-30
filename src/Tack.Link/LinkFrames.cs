using System.Buffers.Binary;
using System.Text.Json;

namespace Tack.Link;

/// <summary>
/// Messages on a stream: each one is its length (4 bytes, little-endian) and
/// then that many bytes of UTF-8 JSON. A length says where a message ends
/// without scanning for one, and caps what a reader takes in
/// (<see cref="LinkProtocol.MaxMessageBytes"/>).
/// </summary>
public static class LinkFrames
{
    const int HeaderBytes = 4;

    /// <summary>The message as its frame: the length, then the JSON.</summary>
    public static byte[] Frame(LinkMessage message)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(message, LinkJsonContext.Default.LinkMessage);
        var frame = new byte[HeaderBytes + json.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frame, json.Length);
        json.CopyTo(frame, HeaderBytes);
        return frame;
    }

    /// <summary>Writes one message and flushes it, so the other side has it at once.</summary>
    public static async Task WriteAsync(Stream stream, LinkMessage message, CancellationToken cancel = default)
    {
        await stream.WriteAsync(Frame(message), cancel).ConfigureAwait(false);
        await stream.FlushAsync(cancel).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the next message. Null when the stream ends cleanly between two
    /// messages: the other side closed it.
    /// </summary>
    /// <exception cref="InvalidDataException">
    /// The stream ended inside a message, or what came is not a message of
    /// this protocol: a length out of bounds, JSON that does not parse, or a
    /// kind this build does not know.
    /// </exception>
    public static async Task<LinkMessage?> ReadAsync(Stream stream, CancellationToken cancel = default)
    {
        var header = new byte[HeaderBytes];
        var got = await stream.ReadAtLeastAsync(header, HeaderBytes, throwOnEndOfStream: false, cancel).ConfigureAwait(false);
        if (got == 0)
        {
            return null;
        }
        if (got < HeaderBytes)
        {
            throw new InvalidDataException("The stream ended inside a message's length.");
        }
        var length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length is <= 0 or > LinkProtocol.MaxMessageBytes)
        {
            throw new InvalidDataException($"A message of {length} bytes is not one of the link's.");
        }
        var json = new byte[length];
        if (await stream.ReadAtLeastAsync(json, length, throwOnEndOfStream: false, cancel).ConfigureAwait(false) < length)
        {
            throw new InvalidDataException("The stream ended inside a message.");
        }
        return Parse(json);
    }

    /// <summary>One message's JSON, as <see cref="ReadAsync"/> reads it.</summary>
    public static LinkMessage Parse(ReadOnlySpan<byte> json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, LinkJsonContext.Default.LinkMessage)
                ?? throw new InvalidDataException("A message was null.");
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            // NotSupportedException: a kind this build does not know, or none.
            throw new InvalidDataException("A message did not parse.", e);
        }
    }
}
