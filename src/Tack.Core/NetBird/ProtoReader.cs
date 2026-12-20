namespace Tack.Core.NetBird;

/// <summary>
/// Reads one protobuf message's fields in order: as much of the wire format as
/// the few text and message fields Tack takes from NetBird's status need.
/// Every other field is stepped over, so a NetBird that adds fields reads the
/// same. Throws <see cref="InvalidDataException"/> on bytes that are not a
/// message.
/// </summary>
public ref struct ProtoReader(ReadOnlySpan<byte> message)
{
    ReadOnlySpan<byte> _rest = message;

    /// <summary>
    /// The next length-delimited field (text, bytes or a message within): its
    /// number and its bytes. False at the end of the message.
    /// </summary>
    public bool Next(out int field, out ReadOnlySpan<byte> value)
    {
        while (!_rest.IsEmpty)
        {
            var key = Varint();
            field = (int)(key >> 3);
            switch (key & 7)
            {
                case 0:
                    Varint();
                    break;
                case 1:
                    Skip(8);
                    break;
                case 2:
                    var length = Varint();
                    if (length > (ulong)_rest.Length)
                    {
                        throw new InvalidDataException("A field runs past the end of the message.");
                    }
                    value = _rest[..(int)length];
                    _rest = _rest[(int)length..];
                    return true;
                case 5:
                    Skip(4);
                    break;
                default:
                    throw new InvalidDataException($"Wire type {key & 7} is not one Tack reads.");
            }
        }
        field = 0;
        value = default;
        return false;
    }

    ulong Varint()
    {
        ulong value = 0;
        for (var shift = 0; shift < 64; shift += 7)
        {
            if (_rest.IsEmpty)
            {
                throw new InvalidDataException("A number runs past the end of the message.");
            }
            var b = _rest[0];
            _rest = _rest[1..];
            value |= (ulong)(b & 0x7f) << shift;
            if (b < 0x80)
            {
                return value;
            }
        }
        throw new InvalidDataException("A number is longer than ten bytes.");
    }

    void Skip(int count)
    {
        if (count > _rest.Length)
        {
            throw new InvalidDataException("A field runs past the end of the message.");
        }
        _rest = _rest[count..];
    }
}
