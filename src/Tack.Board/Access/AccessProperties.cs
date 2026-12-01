using Tack.Core.Pinboard.Access;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Accessibility;

namespace Tack.Board.Access;

/// <summary>
/// An element's UI Automation properties, as the XAML board's peers gave
/// them: its control type, name, class and automation id, the list's
/// description and orientation, a print's place in the set, which elements
/// take the keyboard and which has it, and which are scrolled out of sight.
/// Anything else is left empty, for UI Automation's defaults. Names are
/// worked out when asked, so a print's age is never stale.
/// </summary>
static class AccessProperties
{
    /// <summary>Activity id of the board's announcements: a newer one replaces one still being said.</summary>
    public const string Announcement = "Tack.Board.Announcement";

    /// <summary>The value of <paramref name="id"/> for <paramref name="node"/>; an empty VARIANT if it has none.</summary>
    public static VARIANT Of(AccessNode node, UIA_PROPERTY_ID id, AccessScene scene) => id switch
    {
        UIA_PROPERTY_ID.UIA_ControlTypePropertyId => Variants.Int((int)ControlType(node.Role)),
        UIA_PROPERTY_ID.UIA_NamePropertyId => Variants.Text(Name(node, scene)),
        UIA_PROPERTY_ID.UIA_ClassNamePropertyId => Variants.Text(BoardTree.ClassNameOf(node.Part)),
        UIA_PROPERTY_ID.UIA_AutomationIdPropertyId when node.Part == AccessPart.Board => Variants.Text(BoardTree.BoardId),
        UIA_PROPERTY_ID.UIA_FullDescriptionPropertyId when node.Part == AccessPart.Board =>
            Variants.Text(BoardTree.DescriptionOf(node, scene.Count)),
        UIA_PROPERTY_ID.UIA_OrientationPropertyId when node.Part == AccessPart.Board => Variants.Int((int)OrientationType.OrientationType_Horizontal),
        UIA_PROPERTY_ID.UIA_PositionInSetPropertyId when node.Part == AccessPart.Print => Variants.Int(node.Index + 1),
        UIA_PROPERTY_ID.UIA_SizeOfSetPropertyId when node.Part == AccessPart.Print => Variants.Int(scene.Count),
        UIA_PROPERTY_ID.UIA_IsKeyboardFocusablePropertyId => Variants.Bool(BoardTree.IsFocusable(node.Part)),
        UIA_PROPERTY_ID.UIA_HasKeyboardFocusPropertyId => Variants.Bool(scene.FocusKey == node.Key),
        UIA_PROPERTY_ID.UIA_IsOffscreenPropertyId => Variants.Bool(scene.Offscreen(node)),
        UIA_PROPERTY_ID.UIA_IsControlElementPropertyId or UIA_PROPERTY_ID.UIA_IsContentElementPropertyId
            or UIA_PROPERTY_ID.UIA_IsEnabledPropertyId => Variants.Bool(true),
        _ => default,
    };

    public static string Name(AccessNode node, AccessScene scene) =>
        BoardTree.NameOf(node, scene.Line, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

    public static UIA_CONTROLTYPE_ID ControlType(AccessRole role) => role switch
    {
        AccessRole.List => UIA_CONTROLTYPE_ID.UIA_ListControlTypeId,
        AccessRole.ListItem => UIA_CONTROLTYPE_ID.UIA_ListItemControlTypeId,
        AccessRole.Button => UIA_CONTROLTYPE_ID.UIA_ButtonControlTypeId,
        AccessRole.Text => UIA_CONTROLTYPE_ID.UIA_TextControlTypeId,
        _ => UIA_CONTROLTYPE_ID.UIA_GroupControlTypeId,
    };

    /// <summary>The patterns <paramref name="node"/> answers to: the list's selection, an item's, a button's press, and bringing a print into view.</summary>
    public static bool Has(AccessNode node, UIA_PATTERN_ID pattern) => pattern switch
    {
        UIA_PATTERN_ID.UIA_SelectionPatternId => node.Part == AccessPart.Board,
        UIA_PATTERN_ID.UIA_SelectionItemPatternId => node.Part == AccessPart.Print,
        UIA_PATTERN_ID.UIA_InvokePatternId => node.Role == AccessRole.Button,
        UIA_PATTERN_ID.UIA_ScrollItemPatternId => node.Part is AccessPart.Board or AccessPart.Print or AccessPart.Keep or AccessPart.Unpin,
        _ => false,
    };
}
