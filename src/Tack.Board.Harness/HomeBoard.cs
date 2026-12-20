using Tack.Core.Notes;
using Tack.Core.Prints;
using Tack.Core.Settings;
using Tack.Core.Storage;
using Tack.Windows.Imaging;
using Tack.Windows.Shell;

namespace Tack.Board.Harness;

/// <summary>
/// The prints and settings of a Tack home (TACK_HOME's shape), read as Tack
/// restores them at startup: in their saved order, each pinned again with
/// its thumbnail made from its file, so the board shows them as the XAML
/// board does. Only reads: it never writes or moves anything in the home.
/// </summary>
static class HomeBoard
{
    public static async Task<(IReadOnlyList<Print> Prints, TackSettings Settings)> LoadAsync(string home)
    {
        var now = History.NowMs();
        var (saved, _) = BoardFile.Load(Path.Combine(home, "Roaming", "board.json"), now);
        var notes = Path.Combine(home, "Local", "Notes");
        var board = new Core.Prints.Board();
        foreach (var print in saved.Prints)
        {
            if (RestoreCheck.Of(print, notes) != Restoring.Try)
            {
                continue;
            }
            var arrival = new Arrival.Restored(print.PinnedAt, print.KeptAt, print.PlacedAt);
            switch (print.Kind)
            {
                case Kind.Note:
                    board.PinNote(print.Path, NoteFiles.Read(print.Path), arrival, now);
                    break;
                case Kind.File:
                    var folder = Directory.Exists(print.Path);
                    var facts = new FileFacts(folder, folder ? 0 : new FileInfo(print.Path).Length, ShellTypes.NameOf(print.Path, folder));
                    board.PinFile(print.Path, await ShellThumbnail.MakeAsync(print.Path).ConfigureAwait(false), facts, arrival, now);
                    break;
                default:
                    board.Pin(print.Path, await Thumbs.MakeAsync(print.Path).ConfigureAwait(false), print.Origin, arrival, now);
                    break;
            }
        }
        return ([.. board.Prints], saved.Settings);
    }
}
