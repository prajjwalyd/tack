using Tack.Core.Prints;

namespace Tack.Core.Pinboard.Access;

/// <summary>
/// One element of the board's screen-reader tree: what it stands for, a key
/// that names it for as long as it exists (a print's follows the print
/// wherever it moves), the print it belongs to with its place in the row,
/// and its children in order. Its words are <see cref="BoardTree"/>'s, worked
/// out each time they are asked, so a print's age is never stale.
/// </summary>
public sealed record AccessNode(AccessPart Part, string Key, Print? Print = null, int Index = -1)
{
    public IReadOnlyList<AccessNode> Children { get; init; } = [];

    /// <summary>The broom's: how many unkept prints it would clear.</summary>
    public int Count { get; init; }

    public string? UpdateLabel { get; init; }

    public AccessRole Role => BoardTree.RoleOf(Part);
}
