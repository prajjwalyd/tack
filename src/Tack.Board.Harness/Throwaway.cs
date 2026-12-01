using Tack.Core.Prints;

namespace Tack.Board.Harness;

/// <summary>What the fake app hands a drag out: a copy of the print in the harness's own temp folder, never the print's own file.</summary>
static class Throwaway
{
    /// <summary>A copy of the print to drag: its thumbnail, or a note's text.</summary>
    public static string Copy(Print print)
    {
        var folder = Path.Combine(Path.GetTempPath(), "tack-board-harness-drags");
        Directory.CreateDirectory(folder);
        if (print.Note is { } note)
        {
            var text = Path.Combine(folder, $"{FileName(print.Id)}.txt");
            File.WriteAllText(text, note.Link ?? note.Text);
            return text;
        }
        var picture = Path.Combine(folder, $"{FileName(print.Id)}.jpg");
        File.WriteAllBytes(picture, print.Thumb?.Jpeg ?? []);
        return picture;
    }

    /// <summary>Text cut short for a log line.</summary>
    public static string Short(string text) => text.Length <= 60 ? text.ReplaceLineEndings(" ") : text[..60].ReplaceLineEndings(" ") + "...";

    /// <summary>An id as a file name: its first characters that a name may hold.</summary>
    static string FileName(string id) => new([.. id.Where(char.IsLetterOrDigit).Take(12)]);
}
