namespace Tack.Core.Phone.Serving;

/// <summary>
/// What a listening page is sent when something it shows may have changed:
/// one Server-Sent Event, a message saying "change", and nothing of the
/// board itself. The page then asks for the board (GET /api/board), which
/// checks the device as every request does and answers 304 if nothing it
/// shows changed.
/// </summary>
internal static class ChangeEvent
{
    public static readonly byte[] Bytes = "data: change\n\n"u8.ToArray();
}
