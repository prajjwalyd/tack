using System.Globalization;
using Tack.Core.Pinboard.Words;

namespace Tack.Core.Pinboard.Access;

/// <summary>
/// The board as screen readers see it, as the XAML board's automation peers
/// showed it: under the board's window, a horizontal list named "Tack board"
/// whose items are the prints it holds, in row order, each named in words
/// (<see cref="Labels.For"/>) with its Keep and Unpin buttons as children;
/// then the status line that holds what was last said; then, while it shows,
/// the tip with its words and its close button. The felt, the hint card, the
/// captions and the pins are only pictures and are not in it. An empty
/// board's list says how to fill it.
/// </summary>
public static class BoardTree
{
    public const string BoardKey = "board";
    public const string StatusKey = "status";
    public const string TipKey = "tip";
    public const string TipWordsKey = "tip/words";
    public const string TipCloseKey = "tip/close";

    /// <summary>The list's automation id: the XAML board's element was named so.</summary>
    public const string BoardId = "Board";

    public static string PrintKey(string id) => "print/" + id;

    public static string KeepKey(string id) => PrintKey(id) + "/keep";

    public static string UnpinKey(string id) => PrintKey(id) + "/unpin";

    /// <summary>
    /// The tree for the prints the list holds (<paramref name="listed"/>, in
    /// row order: as a virtualized list, the prints near the view and the
    /// keyboard's), with the tip if it shows.
    /// </summary>
    public static AccessTree Build(IReadOnlyList<AccessPrint> listed, bool tip)
    {
        var prints = listed.Select(entry => new AccessNode(AccessPart.Print, PrintKey(entry.Print.Id), entry.Print, entry.Index)
        {
            Children =
            [
                new AccessNode(AccessPart.Keep, KeepKey(entry.Print.Id), entry.Print, entry.Index),
                new AccessNode(AccessPart.Unpin, UnpinKey(entry.Print.Id), entry.Print, entry.Index),
            ],
        }).ToList();
        var top = new List<AccessNode>
        {
            new(AccessPart.Board, BoardKey) { Children = prints },
            new(AccessPart.Status, StatusKey),
        };
        if (tip)
        {
            top.Add(new AccessNode(AccessPart.Tip, TipKey)
            {
                Children = [new AccessNode(AccessPart.TipWords, TipWordsKey), new AccessNode(AccessPart.TipClose, TipCloseKey)],
            });
        }
        return new AccessTree(top);
    }

    public static AccessRole RoleOf(AccessPart part) => part switch
    {
        AccessPart.Board => AccessRole.List,
        AccessPart.Print => AccessRole.ListItem,
        AccessPart.Keep or AccessPart.Unpin or AccessPart.TipClose => AccessRole.Button,
        AccessPart.Status or AccessPart.TipWords => AccessRole.Text,
        _ => AccessRole.Group,
    };

    /// <summary>The element's class name, as the XAML board's peers named theirs.</summary>
    public static string ClassNameOf(AccessPart part) => part switch
    {
        AccessPart.Board => "TackBoard",
        AccessPart.Print => "TackPrint",
        AccessPart.Keep or AccessPart.Unpin => "TackPrintButton",
        AccessPart.Status => "TackStatusLine",
        AccessPart.Tip => "TackTip",
        AccessPart.TipWords => "TackTipWords",
        _ => "TackTipButton",
    };

    /// <summary>
    /// What <paramref name="node"/> is called now: <paramref name="statusLine"/>
    /// for the status line, a print's words worked out at <paramref name="nowMs"/>.
    /// </summary>
    public static string NameOf(AccessNode node, string statusLine, long nowMs, CultureInfo? culture = null, TimeZoneInfo? zone = null) => node.Part switch
    {
        AccessPart.Board => Labels.Board,
        AccessPart.Print => Labels.For(node.Print!, nowMs, culture, zone),
        AccessPart.Keep => Labels.KeepButton(node.Print!.Kept),
        AccessPart.Unpin => Labels.UnpinButton,
        AccessPart.Status => statusLine,
        AccessPart.Tip => Labels.Tip,
        AccessPart.TipWords => Labels.TipWords,
        _ => Labels.Close,
    };

    /// <summary>The list's description while the row holds none of <paramref name="count"/>; nothing for the rest.</summary>
    public static string DescriptionOf(AccessNode node, int count) =>
        node.Part == AccessPart.Board && count == 0 ? Labels.EmptyBoard : string.Empty;

    /// <summary>Whether the keyboard can be on it: a print (one at a time, the row's roving focus) or the tip's close button.</summary>
    public static bool IsFocusable(AccessPart part) => part is AccessPart.Print or AccessPart.TipClose;
}
