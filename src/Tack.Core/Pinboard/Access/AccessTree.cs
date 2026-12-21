namespace Tack.Core.Pinboard.Access;

/// <summary>
/// The board's screen-reader tree as it is now (<see cref="BoardTree.Build"/>),
/// found by key and walked as a screen reader walks it: an element's parent
/// (null for the top ones, whose parent is the board's window), its first
/// and last child, and its siblings either side.
/// </summary>
public sealed class AccessTree
{
    readonly Dictionary<string, (AccessNode Node, AccessNode? Parent, IReadOnlyList<AccessNode> Siblings, int At)> _entries = [];

    public AccessTree(IReadOnlyList<AccessNode> top)
    {
        Top = top;
        Index(top, null);
    }

    /// <summary>The elements right under the board's window, in order.</summary>
    public IReadOnlyList<AccessNode> Top { get; }

    /// <summary>Every element, parents before their children.</summary>
    public IEnumerable<AccessNode> All => _entries.Values.Select(entry => entry.Node);

    public AccessNode? Find(string key) => _entries.TryGetValue(key, out var entry) ? entry.Node : null;

    /// <summary>The element's parent; null for a top one, or one not in the tree.</summary>
    public AccessNode? Parent(string key) => _entries.TryGetValue(key, out var entry) ? entry.Parent : null;

    public AccessNode? Next(string key) => Sibling(key, 1);

    public AccessNode? Previous(string key) => Sibling(key, -1);

    /// <summary>The element's first child; with no key, the first top one.</summary>
    public AccessNode? FirstChild(string? key) => Children(key) is { Count: > 0 } children ? children[0] : null;

    /// <summary>The element's last child; with no key, the last top one.</summary>
    public AccessNode? LastChild(string? key) => Children(key) is { Count: > 0 } children ? children[^1] : null;

    IReadOnlyList<AccessNode>? Children(string? key) => key is null ? Top : Find(key)?.Children;

    AccessNode? Sibling(string key, int step)
    {
        if (!_entries.TryGetValue(key, out var entry))
        {
            return null;
        }
        var at = entry.At + step;
        return at >= 0 && at < entry.Siblings.Count ? entry.Siblings[at] : null;
    }

    void Index(IReadOnlyList<AccessNode> nodes, AccessNode? parent)
    {
        for (var i = 0; i < nodes.Count; i++)
        {
            _entries[nodes[i].Key] = (nodes[i], parent, nodes, i);
            Index(nodes[i].Children, nodes[i]);
        }
    }
}
