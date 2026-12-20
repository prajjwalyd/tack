using Tack.Core.Files;
using Tack.Core.Notes;
using Tack.Core.Thumbnails;

namespace Tack.Core.Prints;

/// <summary>
/// One screenshot, note or file pinned to the board. Tack points at screenshot
/// files and other files where they already are and leaves them there;
/// captures and notes are files Tack wrote itself, so nobody else knows they
/// are there and Tack cleans them up.
/// </summary>
public sealed record Print
{
    /// <summary>Opaque and stable for the print's life on the board; never saved.</summary>
    public required string Id { get; init; }

    public required string Path { get; init; }

    /// <summary>The file name, e.g. "Screenshot 2026-10-07 231455.png".</summary>
    public string Name { get; init; } = string.Empty;

    public Kind Kind { get; init; }

    /// <summary>The picture's thumbnail, or a file's from Windows; null for a note, or a file Windows drew nothing for.</summary>
    public Thumb? Thumb { get; init; }

    /// <summary>When it was first pinned, ms since the Unix epoch. Survives restarts; the history ages prints by it.</summary>
    public long PinnedAt { get; init; }

    /// <summary>When it was kept, ms since the Unix epoch; null if it is not kept.</summary>
    public long? KeptAt { get; init; }

    /// <summary>
    /// Where the print was moved to along the row, as a time that stands in
    /// for when it was kept (or pinned, if it is not kept) in the row's
    /// order; null if it was never moved. Keeping it or letting it go clears it.
    /// </summary>
    public long? PlacedAt { get; init; }

    /// <summary>A note's text and link; null for a screenshot.</summary>
    public NoteBody? Note { get; init; }

    /// <summary>The file's stamp when its thumbnail was made, so an edit can be told from a stray event.</summary>
    public FileStamp? Stamp { get; init; }

    public Origin Origin { get; init; }

    /// <summary>A file print's folder flag, size and type; null for a picture or a note.</summary>
    public FileFacts? File { get; init; }

    /// <summary>When a live arrival reached the board, on the monotonic clock; null for a restored print.</summary>
    public TimeSpan? Arrived { get; init; }

    /// <summary>Kept prints lead the row and never age out.</summary>
    public bool Kept => KeptAt.HasValue;

    /// <summary>The original picture's size in pixels; 0 for a note.</summary>
    public int Width => Thumb?.Width ?? 0;

    public int Height => Thumb?.Height ?? 0;

    public ulong? Hash => Thumb?.Hash;

    public bool IsNote => Kind == Kind.Note;

    public bool IsFile => Kind == Kind.File;

    /// <summary>Tack wrote this print's file, so Tack recycles it when the print leaves the board.</summary>
    public bool Owned => Origin == Origin.Capture;
}
