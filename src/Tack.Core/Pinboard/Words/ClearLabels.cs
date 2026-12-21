namespace Tack.Core.Pinboard.Words;

/// <summary>
/// The words of Clear board, as the XAML board says them: the broom's name
/// for screen readers and its tooltip, the notice that offers Undo, what is said with it,
/// and what Undo says once the prints are back.
/// </summary>
public static class ClearLabels
{
    /// <summary>The notice's Undo button.</summary>
    public const string Undo = "Undo";

    /// <summary>The broom's name: how many unkept prints it would clear.</summary>
    public static string Button(int count) => $"Clear {count} unkept {Items(count)}";

    /// <summary>The broom's tooltip.</summary>
    public static string Tip(int count) => $"Clear {count} {Items(count)}";

    /// <summary>The notice after a clear, before its Undo.</summary>
    public static string Cleared(int count) => $"Cleared {count} {Items(count)}";

    /// <summary>The notice as the pill shows it, a dot between the words and Undo.</summary>
    public static string Shown(int count) => Cleared(count) + " ·";

    /// <summary>What is said as the notice comes up.</summary>
    public static string Said(int count) => Cleared(count) + ". Undo available.";

    /// <summary>Said once Undo has put the prints back.</summary>
    public static string Restored(int count) => $"Restored {count} {Items(count)}";

    static string Items(int count) => count == 1 ? "item" : "items";
}
