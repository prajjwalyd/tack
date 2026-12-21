using Tack.Board.Prints;
using Tack.Core.Pinboard.Access;
using Tack.Core.Pinboard.Words;
using Tack.Core.Prints;
using Windows.Win32.UI.Accessibility;

namespace Tack.Board.Access;

/// <summary>
/// Tells screen readers a name changed, as the XAML board's peers did when a
/// name was set: a print's (kept, or its note's words) and its Keep
/// button's, the broom's as the count of unkept prints changes, and the
/// status line's as its words come and go. Only for elements a screen reader
/// was handed, while one could hear. UI thread only.
/// </summary>
sealed class AccessNames(AccessEvents events, Func<string, AccessElement?> known)
{
    /// <summary>A print changed: its name and its Keep button's name may have.</summary>
    public void Updated(PrintItem item, Print old)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Name(BoardTree.PrintKey(item.Id), Labels.For(old, now), Labels.For(item.Print, now));
        Name(BoardTree.KeepKey(item.Id), Labels.KeepButton(old.Kept), Labels.KeepButton(item.Print.Kept));
    }

    /// <summary>The broom would clear <paramref name="now"/> prints, not <paramref name="was"/>.</summary>
    public void Clear(int was, int now) => Name(BoardTree.ClearKey, ClearLabels.Button(was), ClearLabels.Button(now));

    /// <summary>The status line holds <paramref name="now"/>, not <paramref name="was"/>.</summary>
    public void Line(string was, string now) => Name(BoardTree.StatusKey, was, now);

    void Name(string key, string was, string now)
    {
        if (was != now && events.Served && events.Listening && known(key) is { } element)
        {
            events.Property(element, UIA_PROPERTY_ID.UIA_NamePropertyId, Variants.Text(was), Variants.Text(now));
        }
    }
}
