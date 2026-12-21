using System.Text;
using System.Text.Json;
using Tack.Core.Prints;
using Tack.Windows.Imaging;

namespace Tack.Board.Harness;

/// <summary>
/// Writes a synthetic board as a Tack home, the shape TACK_HOME takes: the
/// photos as JPEG files, the notes in Local\Notes, a linked file, and
/// Roaming\board.json listing them with the look. Both boards read it, so a
/// comparison shows the same prints. Only ever into a folder it is given.
/// </summary>
static class SyntheticHome
{
    public static async Task WriteAsync(string home, int count, string? felt, string? frame, string? paper, int? size = null)
    {
        var roaming = Directory.CreateDirectory(Path.Combine(home, "Roaming")).FullName;
        var notes = Directory.CreateDirectory(Path.Combine(home, "Local", "Notes")).FullName;
        var pictures = Directory.CreateDirectory(Path.Combine(home, "Pictures")).FullName;
        var files = Directory.CreateDirectory(Path.Combine(home, "Files")).FullName;
        var now = History.NowMs();
        var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartObject();
            json.WriteNumber("version", 3);
            json.WriteStartArray("prints");
            for (var i = 0; i < count; i++)
            {
                var (pinned, kept) = SyntheticBoard.TimesOf(i, count, now);
                var kind = SyntheticBoard.KindOf(i);
                var path = kind switch
                {
                    Kind.Note => await NoteAsync(notes, i).ConfigureAwait(false),
                    Kind.File => await FileAsync(files, i).ConfigureAwait(false),
                    _ => await PhotoAsync(pictures, i).ConfigureAwait(false),
                };
                json.WriteStartObject();
                json.WriteString("path", path);
                if (kind != Kind.Image)
                {
                    json.WriteString("kind", kind == Kind.Note ? "note" : "file");
                }
                json.WriteBoolean("capture", kind == Kind.Note);
                json.WriteNumber("pinnedAt", pinned);
                json.WriteBoolean("kept", kept.HasValue);
                if (kept is { } keptAt)
                {
                    json.WriteNumber("keptAt", keptAt);
                }
                else
                {
                    json.WriteNull("keptAt");
                }
                json.WriteEndObject();
            }
            json.WriteEndArray();
            if (size is { } percent)
            {
                json.WriteNumber("boardSize", percent);
            }
            json.WriteStartObject("appearance");
            Write(json, "felt", felt);
            Write(json, "frame", frame);
            Write(json, "paper", paper);
            json.WriteEndObject();
            json.WriteEndObject();
        }
        await File.WriteAllBytesAsync(Path.Combine(roaming, "board.json"), stream.ToArray()).ConfigureAwait(false);
    }

    static void Write(Utf8JsonWriter json, string name, string? value)
    {
        if (value is not null)
        {
            json.WriteString(name, value);
        }
    }

    static async Task<string> PhotoAsync(string folder, int index)
    {
        var picture = SyntheticPictures.Make(index);
        var path = Path.Combine(folder, $"photo-{index}.jpg");
        await File.WriteAllBytesAsync(path, await PictureEncoder.JpegAsync(picture, Math.Max(picture.Width, picture.Height), 90).ConfigureAwait(false)).ConfigureAwait(false);
        return path;
    }

    static async Task<string> NoteAsync(string folder, int index)
    {
        var path = Path.Combine(folder, $"note-{index}.txt");
        await File.WriteAllTextAsync(path, SyntheticBoard.Notes[index % SyntheticBoard.Notes.Length], new UTF8Encoding(false)).ConfigureAwait(false);
        return path;
    }

    static async Task<string> FileAsync(string folder, int index)
    {
        var path = Path.Combine(folder, SyntheticBoard.FileNameOf(index));
        await File.WriteAllTextAsync(path, "quarter,prints\nQ1,12\nQ2,18\nQ3,27\n").ConfigureAwait(false);
        return path;
    }
}
