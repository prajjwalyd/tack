using Tack.Core.Notes;
using Tack.Core.Prints;
using Tack.Windows.Imaging;

namespace Tack.Board.Harness;

/// <summary>
/// A synthetic board of N prints: mostly photos of every shape, a note now
/// and then (plain text or a link), now and then a linked file, the second
/// print kept; pinned a minute apart, the oldest first. Made in memory, or
/// written as a Tack home (see <see cref="SyntheticHome"/>) so the XAML board
/// can show the very same prints.
/// </summary>
static class SyntheticBoard
{
    public static readonly string[] Notes =
    [
        "Pick up the prints from the lab before Friday, and ask about the frames for the hallway.",
        "https://github.com/prajjwalyd/tack/releases/tag/v0.3.1",
        "Standup moved to 10:30. Bring the numbers from last week's board review.",
    ];

    /// <summary>Print <paramref name="index"/>'s file name, when it is a linked file: each its own file.</summary>
    public static string FileNameOf(int index) => index == 5 ? "Quarterly numbers.csv" : $"Report {index}.csv";

    /// <summary>What print <paramref name="index"/> is.</summary>
    public static Kind KindOf(int index) => index % 9 == 5 ? Kind.File : index % 6 == 2 ? Kind.Note : Kind.Image;

    /// <summary>When print <paramref name="index"/> of <paramref name="count"/> was pinned, and kept if it is.</summary>
    public static (long PinnedAt, long? KeptAt) TimesOf(int index, int count, long nowMs)
    {
        var pinned = nowMs - (count - index) * 60_000L;
        return (pinned, index == 1 ? pinned + 1000 : null);
    }

    /// <summary>The board's prints in row order, made in memory.</summary>
    public static async Task<IReadOnlyList<Print>> MakeAsync(int count)
    {
        var board = new Core.Prints.Board();
        var now = History.NowMs();
        for (var i = 0; i < count; i++)
        {
            var (pinned, kept) = TimesOf(i, count, now);
            var arrival = new Arrival.Restored(pinned, kept);
            switch (KindOf(i))
            {
                case Kind.Note:
                    board.PinNote($"note-{i}.txt", NoteText.Body(Notes[i % Notes.Length])!, arrival, now);
                    break;
                case Kind.File:
                    var icon = await Thumbs.FromPictureAsync(SyntheticPictures.Make(1000 + i)).ConfigureAwait(false);
                    board.PinFile($"C:\\Files\\{FileNameOf(i)}", icon, new FileFacts(false, 2048, "CSV file"), arrival, now);
                    break;
                default:
                    var thumb = await Thumbs.FromPictureAsync(SyntheticPictures.Make(i)).ConfigureAwait(false);
                    board.Pin($"C:\\Pictures\\photo-{i}.jpg", thumb, Origin.Folder, arrival, now);
                    break;
            }
        }
        return [.. board.Prints];
    }
}
