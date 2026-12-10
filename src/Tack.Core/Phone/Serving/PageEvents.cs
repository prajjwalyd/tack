namespace Tack.Core.Phone.Serving;

/// <summary>
/// What a listening page is sent, as Server-Sent Events, and nothing of the
/// board itself. A "change" message when something it shows may have
/// changed: the page then asks for the board (GET /api/board), which checks
/// the device as every request does and answers 304 if nothing it shows
/// changed. A "bye" event when a newer page took its place: the page stops
/// listening until it is looked at again, rather than take the place back.
/// </summary>
internal static class PageEvents
{
    public static readonly byte[] Change = "data: change\n\n"u8.ToArray();

    public static readonly byte[] Bye = "event: bye\ndata: bye\n\n"u8.ToArray();
}
