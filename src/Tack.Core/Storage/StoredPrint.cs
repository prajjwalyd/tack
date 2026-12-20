using System.Text.Json.Serialization;

namespace Tack.Core.Storage;

/// <summary>One print in board.json, field for field and in this order.</summary>
internal sealed class StoredPrint
{
    public required string Path { get; set; }

    /// <summary>
    /// "note" for a note, "file" for a file or folder linked where it is;
    /// absent for a screenshot. Read as text, so a kind from a newer Tack
    /// skips that print instead of failing the whole file (as Tack 0.3 skips "file").
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Kind { get; set; }

    public bool Capture { get; set; }

    /// <summary>Ms since the Unix epoch.</summary>
    public ulong? PinnedAt { get; set; }

    public bool Kept { get; set; }

    /// <summary>Ms since the Unix epoch; written as null when the print is not kept.</summary>
    public ulong? KeptAt { get; set; }

    /// <summary>
    /// Where the print was moved to along the row, as a time in ms since the
    /// Unix epoch (<see cref="Prints.Print.PlacedAt"/>); absent if it never
    /// was, so a board nobody reordered is written as Tack 0.2 wrote it, and
    /// an older Tack, which skips it, sorts the row by time again.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ulong? PlacedAt { get; set; }
}
